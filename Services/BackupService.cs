using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MySqlConnector;

namespace ArcangelPos.Services
{
    /// <summary>
    /// Realiza un respaldo lógico (dump) de la base de datos y lo guarda en la
    /// carpeta "Backup" ubicada en la raíz de instalación de la aplicación.
    /// No depende de mysqldump: genera el script usando MySqlConnector.
    /// </summary>
    public static class BackupService
    {
        // Número máximo de respaldos que se conservan en la carpeta Backup.
        private const int MaxBackupsToKeep = 5;

        /// <summary>
        /// Ruta de la carpeta de respaldos (raíz de instalación + "Backup").
        /// </summary>
        public static string BackupFolder
            => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backup");

        /// <summary>
        /// Elimina los respaldos antiguos manteniendo solo los 5 más recientes.
        /// </summary>
        public static void PruneOldBackups()
        {
            try
            {
                if (!Directory.Exists(BackupFolder)) return;

                var files = new DirectoryInfo(BackupFolder)
                    .GetFiles("*.sql")
                    .OrderByDescending(f => f.CreationTime)
                    .ThenByDescending(f => f.Name)
                    .Skip(MaxBackupsToKeep);

                foreach (var file in files)
                {
                    try { file.Delete(); }
                    catch { /* ignorar */ }
                }
            }
            catch { /* ignorar */ }
        }

        /// <summary>
        /// Ejecuta un respaldo de la base de datos configurada.
        /// Devuelve la ruta completa del archivo .sql generado.
        /// </summary>
        public static async Task<string> RunBackupAsync()
        {
            var cfg = ConfigService.Current;
            string db = string.IsNullOrWhiteSpace(cfg.DbName) ? "arcangelv2" : cfg.DbName;
            string pwd = SecureStore.Unprotect(cfg.DbPassword);

            string connStr = $"Server={cfg.DbIp};Port={cfg.DbPort};Database={db};Uid={cfg.DbUser};Pwd={pwd};SslMode=None;";

            // Crear carpeta de respaldos
            Directory.CreateDirectory(BackupFolder);
            string file = Path.Combine(BackupFolder, $"backup_{db}_{DateTime.Now:yyyyMMdd_HHmmss}.sql");

            var sb = new StringBuilder();
            sb.AppendLine("-- ============================================================");
            sb.AppendLine("-- Arcangel POS - Backup de Base de Datos");
            sb.AppendLine($"-- Fecha: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"-- Base de datos: {db}");
            sb.AppendLine("-- ============================================================");
            sb.AppendLine("SET NAMES utf8mb4;");
            sb.AppendLine("SET FOREIGN_KEY_CHECKS=0;");
            sb.AppendLine();

            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            // 1. Obtener lista de tablas
            var tables = new List<string>();
            using (var cmd = new MySqlCommand("SHOW TABLES", conn))
            using (var rd = await cmd.ExecuteReaderAsync())
            {
                while (await rd.ReadAsync())
                    tables.Add(rd.GetString(0));
            }

            foreach (var t in tables)
            {
                // 2. DDL (estructura)
                string createSql;
                using (var cmd = new MySqlCommand($"SHOW CREATE TABLE `{t}`", conn))
                using (var rd = await cmd.ExecuteReaderAsync())
                {
                    createSql = await rd.ReadAsync() ? rd.GetString(1) : "";
                }
                sb.AppendLine($"DROP TABLE IF EXISTS `{t}`;");
                sb.AppendLine(createSql.TrimEnd(';') + ";");
                sb.AppendLine();

                // 3. Datos (filas)
                using (var cmd = new MySqlCommand($"SELECT * FROM `{t}`", conn))
                using (var rd = await cmd.ExecuteReaderAsync())
                {
                    int cols = rd.FieldCount;
                    while (await rd.ReadAsync())
                    {
                        var vals = new string[cols];
                        for (int i = 0; i < cols; i++)
                        {
                            vals[i] = await rd.IsDBNullAsync(i)
                                ? "NULL"
                                : "'" + Escape(rd.GetValue(i).ToString()) + "'";
                        }
                        sb.AppendLine($"INSERT INTO `{t}` VALUES ({string.Join(",", vals)});");
                    }
                }
                sb.AppendLine();
            }

            sb.AppendLine("SET FOREIGN_KEY_CHECKS=1;");

            await File.WriteAllTextAsync(file, sb.ToString(), new UTF8Encoding(false));

            // Actualizar fecha del último respaldo
            cfg.LastBackupDate = DateTime.Now;
            ConfigService.Save();

            // Poda: conservar solo los últimos 5 respaldos más recientes
            PruneOldBackups();

            return file;
        }

        /// <summary>
        /// Escapa un valor para insertarlo de forma segura en un literal SQL.
        /// </summary>
        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\")
                    .Replace("'", "''")
                    .Replace("\n", "\\n")
                    .Replace("\r", "\\r")
                    .Replace("\0", "");
        }
    }
}
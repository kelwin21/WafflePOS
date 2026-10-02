using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public class VoucherService
    {
        private readonly DatabaseConnection _db;

        public VoucherService()
        {
            _db = new DatabaseConnection();
            EnsureTableExists();
        }

        private void EnsureTableExists()
        {
            using (var connection = _db.CreateConnection())
            {
                // Create table without the problematic column first
                const string createSql = @"
                    CREATE TABLE IF NOT EXISTS vouchers (
                        id INT AUTO_INCREMENT PRIMARY KEY,
                        descripcion VARCHAR(255),
                        proveedor VARCHAR(255),
                        valor DECIMAL(10,2) NOT NULL,
                        status VARCHAR(20) DEFAULT 'ACTIVO',
                        created_at DATETIME DEFAULT CURRENT_TIMESTAMP
                    )";
                connection.Execute(createSql);
                
                // Safely add optional columns using INFORMATION_SCHEMA check
                SafeAddColumn(connection, "vouchers", "status", "VARCHAR(20) DEFAULT 'ACTIVO'");
                SafeAddColumn(connection, "vouchers", "id_cost_type", "INT NOT NULL DEFAULT 1");
                SafeAddColumn(connection, "vouchers", "id_store", "INT NOT NULL DEFAULT 1");
            }
        }

        private void SafeAddColumn(System.Data.IDbConnection conn, string table, string column, string definition)
        {
            try
            {
                var exists = conn.QueryFirstOrDefault<int>(
                    "SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @table AND COLUMN_NAME = @column",
                    new { table, column });
                if (exists == 0)
                    conn.Execute($"ALTER TABLE {table} ADD COLUMN {column} {definition}");
            }
            catch { }
        }

        public async Task<IEnumerable<Voucher>> GetAll()
        {
            using (var connection = _db.CreateConnection())
            {
                return await connection.QueryAsync<Voucher>("SELECT * FROM vouchers ORDER BY created_at DESC");
            }
        }

        public async Task<bool> Create(Voucher v)
        {
            using (var connection = _db.CreateConnection())
            {
                v.IdStore = 1; // Default store unless multi-store is added
                const string sql = "INSERT INTO vouchers (id_store, id_cost_type, descripcion, proveedor, valor, status, created_at) VALUES (@IdStore, @IdCostType, @Descripcion, @Proveedor, @Valor, @Status, NOW()); SELECT LAST_INSERT_ID();";
                int rows = await connection.ExecuteAsync(sql, v);
                if (rows > 0)
                {
                    // Notificación por correo del vale (fire-and-forget)
                    _ = System.Threading.Tasks.Task.Run(async () =>
                    {
                        try { await EmailService.SendValeEmailAsync(v); }
                        catch (Exception ex) { LoggerService.LogError("[Email] Error enviando notificación de vale", ex); }
                    });
                }
                return rows > 0;
            }
        }

        public async Task<bool> CancelVoucher(int id)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = "UPDATE vouchers SET status = 'ANULADO' WHERE id = @id";
                int rows = await connection.ExecuteAsync(sql, new { id });
                return rows > 0;
            }
        }
    }
}

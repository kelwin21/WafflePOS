using System;
using System.IO;
using System.Text.Json;

namespace ArcangelPos.Services
{
    public class AppSettings
    {
        public string PrinterName { get; set; } = "POS-58";
        public int PrinterWidth { get; set; } = 58;
        public string DbIp { get; set; } = "127.0.0.1";
        public int DbPort { get; set; } = 3306;
        public string DbUser { get; set; } = "root";
        public string DbPassword { get; set; } = "";
        // Nombre de la base de datos (configurable por tienda)
        public string DbName { get; set; } = "pos_waffles";
        public string BusinessName { get; set; } = "";
        // Indica si el asistente de configuración inicial ya se completó
        public bool SetupCompleted { get; set; } = false;
        // Ruta del icono personalizado de la tienda (.ico) - vacío = usar logo por defecto
        public string StoreIcon { get; set; } = "";
        public string AdminPassword { get; set; } = "Ymirkel.21";
        public string VoucherPassword { get; set; } = "1234";
        public int CierrePrintLimit { get; set; } = -1; // -1 for unlimited
        public bool AllowNegativeStock { get; set; } = true;
        public int TableCount { get; set; } = 10;
        public bool AutoStartWithWindows { get; set; } = false;

        // Email / Notificaciones
        public bool EmailEnabled { get; set; } = false;
        public string EmailTo { get; set; } = "";
        public string EmailFrom { get; set; } = "";
        public string EmailPassword { get; set; } = "";
        public string SmtpHost { get; set; } = "smtp.gmail.com";
        public int SmtpPort { get; set; } = 587;

        // Enviar notificación por correo al registrarse cada tipo de operación
        public bool EmailOnSale { get; set; } = false;
        public bool EmailOnApartado { get; set; } = false;
        public bool EmailOnVale { get; set; } = false;
        public bool EmailOnReturn { get; set; } = false;

        // Fecha del último respaldo de base de datos (para el backup semanal)
        public DateTime? LastBackupDate { get; set; } = null;

        // Backup automático de base de datos
        public bool BackupEnabled { get; set; } = true;
        // "daily" (diario), "weekly" (semanal), "ndays" (cada N días)
        public string BackupFrequency { get; set; } = "weekly";
        // Intervalo en días cuando BackupFrequency = "ndays"
        public int BackupDaysInterval { get; set; } = 7;
        // Hora del día en formato HH:mm (ej. "03:00")
        public string BackupTime { get; set; } = "03:00";
    }

    public static class ConfigService
    {
        private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_settings.json");
        public static AppSettings Current { get; private set; } = new AppSettings();

        static ConfigService()
        {
            Load();
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    Current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                string json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json);
            }
            catch { }
        }

        /// <summary>
        /// Cifra los secretos (contraseñas) que aún estén en texto plano usando DPAPI.
        /// Se llama una vez al arrancar la app, como el usuario de Windows que ejecuta el POS.
        /// </summary>
        public static void EnsureSecretsEncrypted()
        {
            bool changed = false;
            if (!string.IsNullOrEmpty(Current.DbPassword) && !SecureStore.IsEncrypted(Current.DbPassword))
            {
                Current.DbPassword = SecureStore.Protect(Current.DbPassword);
                changed = true;
            }
            if (!string.IsNullOrEmpty(Current.EmailPassword) && !SecureStore.IsEncrypted(Current.EmailPassword))
            {
                Current.EmailPassword = SecureStore.Protect(Current.EmailPassword);
                changed = true;
            }
            if (changed) Save();
        }
    }
}

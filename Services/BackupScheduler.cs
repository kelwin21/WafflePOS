using System;
using System.Diagnostics;
using System.Globalization;

namespace ArcangelPos.Services
{
    /// <summary>
    /// Registra una tarea programada de Windows que ejecuta el respaldo de la
    /// base de datos de forma automática, sin necesidad de que la aplicación
    /// esté abierta. La tarea lanza ArcangelPos.exe con el argumento "--backup",
    /// que la aplicación procesa al iniciar.
    /// </summary>
    public static class BackupScheduler
    {
        public const string TaskName = "ArcangelPOS_Backup";

        /// <summary>
        /// Crea o actualiza la tarea programada según la configuración
        /// (frecuencia, intervalo de días y hora). Es idempotente.
        /// </summary>
        public static void RegisterTask(string frequency, int daysInterval, string time)
        {
            try
            {
                string exe = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(exe)) return;

                string schedule = BuildScheduleArgs(frequency, daysInterval, time);

                // /TR: el valor debe estar entre comillas, y la ruta del exe con \"
                string args = $"/Create /TN \"{TaskName}\" /TR \"\\\"{exe}\\\" --backup\" {schedule} /F";

                var psi = new ProcessStartInfo("schtasks.exe", args)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);

                LoggerService.LogInfo($"[Backup] Tarea programada '{TaskName}' registrada: {schedule}.");
            }
            catch (Exception ex)
            {
                LoggerService.LogError("[Backup] No se pudo registrar la tarea programada", ex);
            }
        }

        /// <summary>
        /// Elimina la tarea programada de respaldo.
        /// </summary>
        public static void DeleteTask()
        {
            try
            {
                string args = $"/Delete /TN \"{TaskName}\" /F";
                var psi = new ProcessStartInfo("schtasks.exe", args)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
                LoggerService.LogInfo($"[Backup] Tarea programada '{TaskName}' eliminada.");
            }
            catch (Exception ex)
            {
                LoggerService.LogError("[Backup] No se pudo eliminar la tarea programada", ex);
            }
        }

        private static string BuildScheduleArgs(string frequency, int daysInterval, string time)
        {
            // Normalizar hora a HH:mm
            if (!TimeSpan.TryParseExact(time, "hh\\:mm", CultureInfo.InvariantCulture, out var ts))
            {
                if (!TimeSpan.TryParseExact(time, "H\\:m", CultureInfo.InvariantCulture, out ts))
                    ts = new TimeSpan(3, 0, 0);
            }
            string st = $"{(int)ts.TotalHours:00}:{ts.Minutes:00}";

            switch ((frequency ?? "").ToLowerInvariant())
            {
                case "daily":
                    return $"/SC DAILY /ST {st}";
                case "ndays":
                    int days = daysInterval > 0 ? daysInterval : 1;
                    return $"/SC DAILY /MO {days} /ST {st}";
                case "weekly":
                default:
                    // Semanal, los domingos
                    return $"/SC WEEKLY /D SUN /ST {st}";
            }
        }
    }
}
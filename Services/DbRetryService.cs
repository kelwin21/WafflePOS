using System;
using System.Threading.Tasks;
using ArcangelPos.Data;

namespace ArcangelPos.Services
{
    public static class DbRetryService
    {
        private static readonly DatabaseConnection _db = new DatabaseConnection();
        private static bool _isRetrying = false;
        private static bool _isDbConnected = false;

        public static event Action? OnDatabaseConnected;
        public static event Action<bool>? OnConnectionStatusChanged;

        public static bool IsConnected => _isDbConnected;

        /// <summary>
        /// Comprueba el estado de la BD. Si no está disponible, inicia un ciclo de reintentos en segundo plano cada 10 segundos.
        /// Una vez conectada, dispara el evento OnDatabaseConnected y envía el correo del cierre del día anterior.
        /// </summary>
        public static async Task<bool> CheckConnectionOrStartRetryAsync()
        {
            bool available = await _db.IsDatabaseAvailableAsync();
            _isDbConnected = available;
            OnConnectionStatusChanged?.Invoke(available);

            if (available)
            {
                LoggerService.LogInfo("[DbRetryService] Base de datos conectada.");
                _ = TriggerPostConnectionTasksAsync();
                return true;
            }

            LoggerService.LogWarning("[DbRetryService] Base de datos no disponible. Iniciando reintentos cada 10 segundos...");
            StartRetryLoop();
            return false;
        }

        private static void StartRetryLoop()
        {
            if (_isRetrying) return;
            _isRetrying = true;

            _ = Task.Run(async () =>
            {
                while (_isRetrying && !_isDbConnected)
                {
                    await Task.Delay(10000); // 10 segundos

                    bool available = await _db.IsDatabaseAvailableAsync();
                    if (available)
                    {
                        _isDbConnected = true;
                        _isRetrying = false;

                        LoggerService.LogInfo("[DbRetryService] ¡Conexión con la Base de Datos restablecida exitosamente!");
                        
                        // Notificar cambios
                        OnConnectionStatusChanged?.Invoke(true);
                        OnDatabaseConnected?.Invoke();

                        // Ejecutar tareas post-conexión (como enviar el correo del cierre de caja del día anterior)
                        await TriggerPostConnectionTasksAsync();
                        break;
                    }
                    else
                    {
                        LoggerService.LogInfo("[DbRetryService] Reintento de conexión a la BD fallido. Reintentando en 10 segundos...");
                    }
                }
            });
        }

        private static async Task TriggerPostConnectionTasksAsync()
        {
            try
            {
                LoggerService.LogInfo("[DbRetryService] Ejecutando envío del correo de cierre del día anterior...");
                await EmailService.SendPreviousDayReportAsync();
            }
            catch (Exception ex)
            {
                LoggerService.LogError("[DbRetryService] Error ejecutando tareas post-conexión", ex);
            }
        }
    }
}

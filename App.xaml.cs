using System;
using System.Globalization;
using System.Windows;
using ArcangelPos.Services;
using ArcangelPos.UI;

namespace ArcangelPos
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Set culture to Spanish (Spain) for proper number formatting
            // This ensures comma as decimal separator and period as thousand separator
            var spanishCulture = new CultureInfo("es-ES");
            CultureInfo.DefaultThreadCurrentCulture = spanishCulture;
            CultureInfo.DefaultThreadCurrentUICulture = spanishCulture;
            CultureInfo.CurrentCulture = spanishCulture;
            CultureInfo.CurrentUICulture = spanishCulture;

            // Setup global exception handling
            this.DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            
            LoggerService.LogInfo("Aplicación Iniciada.");

            // Cifrar contraseñas en app_settings.json (DPAPI) si aún están en texto plano
            ConfigService.EnsureSecretsEncrypted();

            // Poda inicial de respaldos (mantiene solo los 5 más recientes)
            BackupService.PruneOldBackups();

            // Modo respaldo: la tarea programada semanal lanza la app con "--backup".
            // Se ejecuta el respaldo y la aplicación se cierra sin mostrar ventanas.
            if (e.Args.Contains("--backup"))
            {
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    try
                    {
                        LoggerService.LogInfo("[Backup] Iniciando respaldo programado (--backup)...");
                        string file = await BackupService.RunBackupAsync();
                        LoggerService.LogInfo($"[Backup] Respaldo completado: {file}");
                    }
                    catch (Exception ex)
                    {
                        LoggerService.LogError("[Backup] Error en respaldo programado", ex);
                    }
                    finally
                    {
                        Dispatcher.Invoke(() => Shutdown());
                    }
                });
                return;
            }

            // Si el sistema no se ha configurado aún, mostrar el asistente de instalación
            if (!ConfigService.Current.SetupCompleted)
            {
                var setup = new SetupWindow();
                setup.Show();
            }
            else
            {
                var login = new LoginWindow();
                login.Show();

                // Registrar/actualizar la tarea programada de respaldo (si está habilitada)
                var cfg = ConfigService.Current;
                if (cfg.BackupEnabled)
                    BackupScheduler.RegisterTask(cfg.BackupFrequency, cfg.BackupDaysInterval, cfg.BackupTime);
                else
                    BackupScheduler.DeleteTask();

                // Respaldo automático: se ejecuta al abrir la app si ya corresponde
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    try
                    {
                        if (!ConfigService.Current.BackupEnabled) return;

                        int intervalDays = ConfigService.Current.BackupFrequency == "ndays"
                            ? ConfigService.Current.BackupDaysInterval
                            : 1;
                        if (ConfigService.Current.BackupFrequency == "weekly") intervalDays = 7;

                        var last = ConfigService.Current.LastBackupDate;
                        bool due = !last.HasValue ||
                                   (DateTime.Today - last.Value.Date).TotalDays >= intervalDays;
                        if (due)
                        {
                            string file = await BackupService.RunBackupAsync();
                            LoggerService.LogInfo($"[Backup] Respaldo automático completado: {file}");
                        }
                    }
                    catch (Exception ex)
                    {
                        LoggerService.LogError("[Backup] Error en respaldo automático", ex);
                    }
                });
            }

            // Limpiar pre-ventas no completadas de días anteriores (en segundo plano)
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    var svc = new PreSaleService();
                    int removed = await svc.DeleteOldPreSalesAsync(1);
                    if (removed > 0)
                        LoggerService.LogInfo($"[PreSale] Se eliminaron {removed} pre-venta(s) de días anteriores.");
                }
                catch (Exception ex)
                {
                    LoggerService.LogError("[PreSale] Error al limpiar pre-ventas antiguas", ex);
                }
            });

            // Enviar/Reintentar reporte automático por correo en segundo plano
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                // Esperar 5 segundos al inicio para asegurar conectividad inicial
                await System.Threading.Tasks.Task.Delay(5000);
                await EmailService.SendPreviousDayReportAsync();
            });
        }

        private void App_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            LoggerService.LogError("Error no manejado en el hilo de UI", e.Exception);
            MessageBox.Show("Ocurrió un error inesperado. Por favor, revise los logs.\n" + e.Exception.Message, "Error Crítico", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                LoggerService.LogError("Error no manejado en el Dominio", ex);
            }
        }
    }
}


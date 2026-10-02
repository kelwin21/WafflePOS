using System;
using System.Linq;
using System.Windows.Controls;
using ArcangelPos.Services;
using System.Windows;

namespace ArcangelPos.UI
{
    public partial class ReportsView : UserControl
    {
        private readonly ReportService _reportService = new ReportService();
        private readonly PrinterService _printerService = new PrinterService();
        private DailyReportModel? _currentReport;

        public ReportsView()
        {
            InitializeComponent();
            ReportDatePicker.SelectedDate = DateTime.Now;

            var currentUser = AuthService.CurrentUser;
            bool isAdmin = currentUser?.Role == "Admin";
            AdminSectionPanel.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void LoadReport(DateTime date)
        {
            try
            {
                _currentReport = await _reportService.GetDailyReportAsync(date, 1);
                PaymentSummaryList.ItemsSource = _currentReport.Summaries;
                
                VentasContadoText.Text = $"$ {_currentReport.TotalSales:N0}";
                ApartadosText.Text = $"$ {_currentReport.TotalApartados:N0}";
                TotalDayText.Text = $"$ {(_currentReport.TotalSales + _currentReport.TotalApartados):N0}";
                AperturaText.Text = $"$ {_currentReport.MontoApertura:N0}";

                if (_currentReport.VentaIdDesde > 0)
                    SaleRangeText.Text = $"#{_currentReport.VentaIdDesde} - #{_currentReport.VentaIdHasta}";
                else
                    SaleRangeText.Text = "Sin ventas";

                VouchersDayGrid.ItemsSource = _currentReport.Vouchers;
                decimal totalVouchers = _currentReport.Vouchers?.Sum(v => v.Valor) ?? 0;
                TotalVouchersText.Text = $"Total vales: $ {totalVouchers:N0}";

                decimal efectivoBruto = _currentReport.Summaries.FirstOrDefault(s => s.PaymentName.ToLower().Contains("efectivo"))?.Total ?? 0;
                decimal efectivoNeto = efectivoBruto - totalVouchers;

                EfectivoNetoText.Text = $"$ {efectivoNeto:N0}";
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al cargar reporte", ex);
                MessageBox.Show("Error al cargar reporte: " + ex.Message);
            }
        }

        private void DatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ReportDatePicker.SelectedDate.HasValue)
            {
                LoadReport(ReportDatePicker.SelectedDate.Value);
            }
        }

        private async void SendEmailOnly_Click(object sender, RoutedEventArgs e)
        {
            if (_currentReport == null)
            {
                MessageBox.Show("No hay datos para enviar el correo.");
                return;
            }

            if (!ConfigService.Current.EmailEnabled || string.IsNullOrWhiteSpace(ConfigService.Current.EmailTo))
            {
                MessageBox.Show("El envío de correos no está habilitado o no se ha configurado el destinatario en Ajustes.", "Email No Configurado", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DateTime reportDate = ReportDatePicker.SelectedDate ?? DateTime.Today;

            try
            {
                await System.Threading.Tasks.Task.Run(() =>
                    EmailService.SendDailyReportAsync(_currentReport, reportDate));
                
                LoggerService.LogInfo("[Cierre] Email de reporte enviado manualmente.");
                MessageBox.Show("✉️ Correo enviado exitosamente.", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception emailEx)
            {
                LoggerService.LogError("Error enviando email de reporte manual", emailEx);
                MessageBox.Show($"⚠️ No se pudo enviar el correo:\n{emailEx.Message}",
                    "Error Email", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void CloseBox_Click(object sender, RoutedEventArgs e)
        {
            if (_currentReport == null)
            {
                MessageBox.Show("No hay datos para imprimir.");
                return;
            }

            var currentUser = AuthService.CurrentUser;
            bool isAdmin = currentUser?.Role == "Admin";
            DateTime reportDate = ReportDatePicker.SelectedDate ?? DateTime.Today;

            if (!isAdmin)
            {
                // 1. Check Date
                if (reportDate.Date != DateTime.Today)
                {
                    MessageBox.Show("Los vendedores solo pueden imprimir el cierre del día actual.", "Acceso Denegado", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 2. Check Print Count
                int limit = ConfigService.Current.CierrePrintLimit;
                if (limit != -1) // If there is a limit
                {
                    int currentCount = GetPrintCount(reportDate);
                    if (currentCount >= limit)
                    {
                        MessageBox.Show($"Ha alcanzado el límite de {limit} impresiones para este cierre.\nSolo un administrador puede imprimir más copias.", "Límite Alcanzado", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }
            }

            try
            {
                _printerService.PrintDailyReport(_currentReport);
                IncrementPrintCount(reportDate);
                MessageBox.Show("Cierre de caja impreso.");

                // Send email report if configured
                if (ConfigService.Current.EmailEnabled && !string.IsNullOrWhiteSpace(ConfigService.Current.EmailTo))
                {
                    try
                    {
                        await System.Threading.Tasks.Task.Run(() =>
                            EmailService.SendDailyReportAsync(_currentReport, reportDate));
                        LoggerService.LogInfo("[Cierre] Email de corte Z enviado correctamente.");
                    }
                    catch (Exception emailEx)
                    {
                        LoggerService.LogError("Error enviando email de cierre de caja", emailEx);
                        MessageBox.Show($"⚠️ El cierre se imprimió, pero el email no pudo enviarse:\n{emailEx.Message}",
                            "Advertencia Email", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al imprimir cierre de caja", ex);
                MessageBox.Show("Error al imprimir cierre: " + ex.Message);
            }
        }

        private string GetHistoryPath() => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "print_history.json");

        private int GetPrintCount(DateTime date)
        {
            try
            {
                string path = GetHistoryPath();
                if (!System.IO.File.Exists(path)) return 0;
                
                string json = System.IO.File.ReadAllText(path);
                var history = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, int>>(json);
                string key = date.ToString("yyyy-MM-dd");
                
                return history != null && history.ContainsKey(key) ? history[key] : 0;
            }
            catch { return 0; }
        }

        private void IncrementPrintCount(DateTime date)
        {
            try
            {
                string path = GetHistoryPath();
                System.Collections.Generic.Dictionary<string, int> history;
                
                if (System.IO.File.Exists(path))
                {
                    string json = System.IO.File.ReadAllText(path);
                    history = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, int>>(json) ?? new System.Collections.Generic.Dictionary<string, int>();
                }
                else
                {
                    history = new System.Collections.Generic.Dictionary<string, int>();
                }

                string key = date.ToString("yyyy-MM-dd");
                if (history.ContainsKey(key)) history[key]++;
                else history[key] = 1;

                string outputJson = System.Text.Json.JsonSerializer.Serialize(history);
                System.IO.File.WriteAllText(path, outputJson);
            }
            catch { }
        }
    }
}

using System;
using System.Windows;
using ArcangelPos.Services;
using System.Globalization;

namespace ArcangelPos.UI
{
    public partial class CashOpeningDialog : Window
    {
        private readonly CashService _cashService;

        public CashOpeningDialog()
        {
            InitializeComponent();
            _cashService = new CashService();
        }

        private async void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            string amountStr = TxtAmount.Text.Replace(".", "").Replace(",", "");
            if (decimal.TryParse(amountStr, out decimal amount))
            {
                bool success = await _cashService.OpenCaja(amount);
                if (success)
                {
                    this.DialogResult = true;
                    this.Close();

                    // Send previous day report email in background (non-blocking)
                    _ = System.Threading.Tasks.Task.Run(async () =>
                    {
                        try
                        {
                            await EmailService.SendPreviousDayReportAsync();
                        }
                        catch (Exception ex)
                        {
                            LoggerService.LogError("Error enviando email de apertura (día anterior)", ex);
                        }
                    });
                }
                else
                {
                    MessageBox.Show("Error al guardar la apertura de caja.");
                }
            }
            else
            {
                MessageBox.Show("Ingrese un monto válido.");
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}

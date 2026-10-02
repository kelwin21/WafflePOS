using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class VouchersView : UserControl
    {
        private readonly VoucherService _voucherService;

        public VouchersView()
        {
            InitializeComponent();
            _voucherService = new VoucherService();
            LoadVouchers();
        }

        private async void LoadVouchers()
        {
            DataGridVouchers.ItemsSource = await _voucherService.GetAll();
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(TxtProveedor.Text) || string.IsNullOrWhiteSpace(TxtValor.Text))
                {
                    MessageBox.Show("Proveedor y Valor son obligatorios");
                    return;
                }

                if (!ValidateAdminPassword()) return;

                if (!decimal.TryParse(TxtValor.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal valor))
                {
                    MessageBox.Show("Ingrese un valor numérico válido");
                    return;
                }

                var voucher = new Voucher
                {
                    Proveedor = TxtProveedor.Text,
                    Descripcion = TxtDescripcion.Text,
                    Valor = valor,
                    IdCostType = 1,
                    Status = "ACTIVO",
                    CreatedAt = DateTime.Now
                };

                bool success = await _voucherService.Create(voucher);
                if (success)
                {
                    MessageBox.Show("Vale registrado correctamente");
                    ClearForm();
                    LoadVouchers();
                }
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al guardar vale", ex);
                MessageBox.Show("Error al guardar el vale. Detalle registrado en logs.");
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Voucher v)
            {
                try
                {
                    new PrinterService().PrintVoucher(v);
                    MessageBox.Show("Imprimiendo vale...");
                }
                catch (Exception ex)
                {
                    LoggerService.LogError("Error al imprimir vale", ex);
                    MessageBox.Show("Error al imprimir: " + ex.Message);
                }
            }
        }

        private async void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Voucher v)
            {
                if (v.Status == "ANULADO") return;

                if (!ValidateAdminPassword()) return;

                if (MessageBox.Show("¿Está seguro de anular este vale?", "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    bool success = await _voucherService.CancelVoucher(v.Id);
                    if (success)
                    {
                        MessageBox.Show("Vale anulado.");
                        LoadVouchers();
                    }
                }
            }
        }

        private bool ValidateAdminPassword()
        {
            var dlg = new PasswordDialog();
            if (dlg.ShowDialog() == true)
            {
                if (dlg.Password == ConfigService.Current.VoucherPassword)
                {
                    return true;
                }
                MessageBox.Show("Contraseña incorrecta.");
            }
            return false;
        }

        private void ClearForm()
        {
            TxtProveedor.Text = "";
            TxtDescripcion.Text = "";
            TxtValor.Text = "";
        }
    }

    public class StatusToEnabledConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            return value?.ToString() == "ACTIVO";
        }
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => null;
    }
}

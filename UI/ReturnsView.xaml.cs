using System;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class ReturnsView : UserControl
    {
        private readonly ReturnService _returnService;
        private readonly AuthService _authService;

        public ReturnsView()
        {
            InitializeComponent();
            _returnService = new ReturnService();
            _authService = new AuthService();
            this.Loaded += ReturnsView_Loaded;
        }

        private async void ReturnsView_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadSales();
        }

        private async System.Threading.Tasks.Task LoadSales()
        {
            try
            {
                SalesCurrentDayGrid.ItemsSource = await _returnService.GetTodaySalesAsync();
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error cargando ventas para devoluciones", ex);
                MessageBox.Show("Error al cargar ventas: " + ex.Message);
            }
        }

        private async void BtnReturn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is Sale sale)
            {
                // Verify Admin Password
                var passwordDialog = new PasswordDialog();
                if (passwordDialog.ShowDialog() == true)
                {
                    bool auth = _authService.ValidateVoucherOrAdminPassword(passwordDialog.Password);
                    if (!auth)
                    {
                        MessageBox.Show("Contraseña incorrecta.", "Restringido", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    if (MessageBox.Show($"¿Está seguro que desea ANULAR la venta #{sale.Id} por $ {sale.PrecioTotal:N0}?\n\nLos productos regresarán al inventario y el dinero se descontará de la caja de hoy.",
                        "Confirmar Anulación", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                    {
                        try
                        {
                            bool success = await _returnService.ProcessReturnAsync(sale.Id);
                            if (success)
                            {
                                MessageBox.Show("Venta anulada correctamente.");
                                await LoadSales();
                            }
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Error procesando anulación: " + ex.Message);
                        }
                    }
                }
            }
        }
    }
}

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class PaymentMethodsView : UserControl
    {
        private readonly PaymentService _paymentService = new PaymentService();
        private MeansOfPayment _selectedPayment;

        public PaymentMethodsView()
        {
            InitializeComponent();
            LoadData();
        }

        private async void LoadData()
        {
            try
            {
                DGPayments.ItemsSource = await _paymentService.GetAllAsync();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar medios de pago: " + ex.Message);
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => LoadData();

        private void DGPayments_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DGPayments.SelectedItem is MeansOfPayment p)
            {
                _selectedPayment = p;
                TxtNombre.Text = p.Nombre;
                TxtComision.Text = p.ComisionPorcentaje > 0 ? p.ComisionPorcentaje.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "0";
            }
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtNombre.Text)) return;

            var p = _selectedPayment ?? new MeansOfPayment();
            p.Nombre = TxtNombre.Text.Trim();

            decimal.TryParse(TxtComision.Text.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal comision);
            p.ComisionPorcentaje = Math.Max(0, comision);

            bool success = await _paymentService.SaveAsync(p);
            if (success)
            {
                MessageBox.Show("Medio de pago guardado.");
                LoadData();
            }
        }

        private async void StatusToggle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton tb && tb.Tag is MeansOfPayment p)
            {
                int newStatus = (tb.IsChecked == true) ? 1 : 0;
                await _paymentService.UpdateStatusAsync(p.Id, newStatus);
                p.Status = newStatus;
            }
        }

        private void Clear_Click(object sender, RoutedEventArgs e) => ClearFields();

        private void ClearFields()
        {
            _selectedPayment = null;
            TxtNombre.Text = "";
            TxtComision.Text = "0";
            DGPayments.SelectedItem = null;
        }
    }
}

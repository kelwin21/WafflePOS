using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class EmployeesView : UserControl
    {
        private readonly VendedorService _vendedorService;
        private Vendedor _selectedVendedor = null;

        public EmployeesView()
        {
            InitializeComponent();
            _vendedorService = new VendedorService();
            LoadEmployees();
        }

        private async void LoadEmployees()
        {
            DataGridEmployees.ItemsSource = await _vendedorService.GetAll();
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtNombre.Text))
            {
                MessageBox.Show("El nombre del vendedor es obligatorio.");
                return;
            }

            decimal.TryParse(TxtPorcentaje.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal porc);
            decimal.TryParse(TxtMonto.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal monto);

            var vendedor = new Vendedor
            {
                Nombre = TxtNombre.Text,
                ComisionPorcentaje = porc,
                ComisionMonto = monto,
                TipoComision = ComboTipo.SelectedIndex,
                Activo = true
            };

            bool success = await _vendedorService.Create(vendedor);
            if (success)
            {
                MessageBox.Show("Vendedor registrado correctamente.");
                TxtNombre.Text = "";
                TxtPorcentaje.Text = "0";
                TxtMonto.Text = "0";
                LoadEmployees();
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            _selectedVendedor = (Vendedor)((Button)sender).DataContext;
            TxtNombre.Text = _selectedVendedor.Nombre;
            TxtPorcentaje.Text = _selectedVendedor.ComisionPorcentaje.ToString();
            TxtMonto.Text = _selectedVendedor.ComisionMonto.ToString();
            ComboTipo.SelectedIndex = _selectedVendedor.TipoComision;
        }

        private void ClearForm()
        {
            _selectedVendedor = null;
            TxtNombre.Text = "";
            TxtPorcentaje.Text = "0";
            TxtMonto.Text = "0";
            ComboTipo.SelectedIndex = 0;
        }
    }
}

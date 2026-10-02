using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class EmpleadosView : UserControl
    {
        private readonly VendedorService _vendedorService = new VendedorService();
        private ObservableCollection<Vendedor> _empleados = new ObservableCollection<Vendedor>();
        private Vendedor _editingVendedor = null;

        public EmpleadosView()
        {
            InitializeComponent();
            EmpleadosGrid.ItemsSource = _empleados;
            LoadEmpleados();
        }

        private async void LoadEmpleados()
        {
            try
            {
                var lista = await _vendedorService.GetAll();
                _empleados.Clear();
                foreach (var v in lista) _empleados.Add(v);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar empleados: " + ex.Message);
            }
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e) => LoadEmpleados();

        private void EmpleadosGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is Vendedor v)
            {
                _editingVendedor = v;
                FormTitle.Text = "Editar Empleado";
                NombreBox.Text = v.Nombre;
                ActivoCheck.IsChecked = v.Activo;
            }
        }

        private async void BtnToggleStatus_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is Vendedor v)
            {
                v.Activo = !v.Activo;
                bool ok = await _vendedorService.Update(v);
                if (ok)
                    LoadEmpleados();
                else
                    MessageBox.Show("No se pudo cambiar el estado.");
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string nombre = NombreBox.Text.Trim().ToUpper();
            if (string.IsNullOrWhiteSpace(nombre))
            {
                MessageBox.Show("Ingrese el nombre del empleado.");
                return;
            }

            bool ok;
            if (_editingVendedor == null)
            {
                var nuevo = new Vendedor { Nombre = nombre, Activo = ActivoCheck.IsChecked == true };
                ok = await _vendedorService.Create(nuevo);
            }
            else
            {
                _editingVendedor.Nombre = nombre;
                _editingVendedor.Activo = ActivoCheck.IsChecked == true;
                ok = await _vendedorService.Update(_editingVendedor);
            }

            if (ok)
            {
                MessageBox.Show("Empleado guardado correctamente.");
                ClearForm();
                LoadEmpleados();
            }
            else
            {
                MessageBox.Show("No se pudo guardar el empleado.");
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e) => ClearForm();

        private void ClearForm()
        {
            _editingVendedor = null;
            FormTitle.Text = "Nuevo Empleado";
            NombreBox.Clear();
            ActivoCheck.IsChecked = true;
        }
    }
}

using System;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class StoresView : UserControl
    {
        private readonly StoreService _storeService = new StoreService();
        private Store _selectedStore;

        public StoresView()
        {
            InitializeComponent();
            LoadStores();
        }

        private async void LoadStores()
        {
            try
            {
                DGStores.ItemsSource = await _storeService.GetAllAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar tiendas: " + ex.Message);
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => LoadStores();

        private void DGStores_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DGStores.SelectedItem is Store s)
            {
                _selectedStore = s;
                TxtNombre.Text = s.Nombre;
                TxtNit.Text = s.Nit;
            }
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtNombre.Text)) return;

            var s = _selectedStore ?? new Store();
            s.Nombre = TxtNombre.Text;
            s.Nit = TxtNit.Text;

            bool success = await _storeService.SaveAsync(s);
            if (success)
            {
                MessageBox.Show("Tienda guardada.");
                ClearFields();
                LoadStores();
            }
        }

        private async void Delete_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is Store s)
            {
                if (MessageBox.Show($"¿Eliminar {s.Nombre}?", "Confirmar", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    await _storeService.DeleteAsync(s.Id);
                    LoadStores();
                }
            }
        }

        private void Clear_Click(object sender, RoutedEventArgs e) => ClearFields();

        private void ClearFields()
        {
            _selectedStore = null;
            TxtNombre.Text = "";
            TxtNit.Text = "";
            DGStores.SelectedItem = null;
        }
    }
}

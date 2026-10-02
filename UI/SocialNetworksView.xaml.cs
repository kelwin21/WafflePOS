using System;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class SocialNetworksView : UserControl
    {
        private readonly SocialNetworkService _snService = new SocialNetworkService();
        private SocialNetwork _selectedSN;

        public SocialNetworksView()
        {
            InitializeComponent();
            LoadData();
        }

        private async void LoadData()
        {
            try
            {
                DGRed.ItemsSource = await _snService.GetAllAsync();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar redes sociales: " + ex.Message);
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => LoadData();

        private void DGRed_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DGRed.SelectedItem is SocialNetwork sn)
            {
                _selectedSN = sn;
                TxtRed.Text = sn.Red;
                TxtCuenta.Text = sn.Cuenta;
            }
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtRed.Text)) return;

            var sn = _selectedSN ?? new SocialNetwork();
            sn.Red = TxtRed.Text;
            sn.Cuenta = TxtCuenta.Text;

            bool success = await _snService.SaveAsync(sn);
            if (success)
            {
                MessageBox.Show("Red social guardada.");
                LoadData();
            }
        }

        private async void Delete_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is SocialNetwork sn)
            {
                if (MessageBox.Show($"¿Eliminar {sn.Red}?", "Confirmar", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    await _snService.DeleteAsync(sn.Id);
                    LoadData();
                }
            }
        }

        private void Clear_Click(object sender, RoutedEventArgs e) => ClearFields();

        private void ClearFields()
        {
            _selectedSN = null;
            TxtRed.Text = "";
            TxtCuenta.Text = "";
            DGRed.SelectedItem = null;
        }
    }
}

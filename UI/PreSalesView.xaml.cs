using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class PreSalesView : UserControl
    {
        private readonly PreSaleService _preSaleService = new PreSaleService();

        public PreSalesView()
        {
            InitializeComponent();
            LoadData();
        }

        private async void LoadData()
        {
            try
            {
                // Eliminar pre-ventas no completadas de días anteriores antes de mostrar
                await _preSaleService.DeleteOldPreSalesAsync(1);
                DGPreSales.ItemsSource = await _preSaleService.GetPreSalesAsync(1); // Store 1 for now
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar pre-ventas: " + ex.Message);
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => LoadData();

        private async void Resume_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is PreSale ps)
            {
                try
                {
                    var details = await _preSaleService.GetPreSaleDetailsAsync(ps.Id);
                    
                    // Find MainWindow and the SalesView inside it
                    var mainWindow = Application.Current.MainWindow as MainWindow;
                    if (mainWindow != null)
                    {
                        var salesView = new SalesView();
                        salesView.LoadFromPreSale(ps, details);
                        
                        mainWindow.MainContent.Children.Clear();
                        mainWindow.MainContent.Children.Add(salesView);
                        
                        // We could delete it now or wait for the sale to finish. 
                        // Usually it's better to wait until finished to avoid data loss.
                        // But for "Retake", typically it disappears from the hold list.
                        await _preSaleService.DeletePreSaleAsync(ps.Id);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al retomar pre-venta: " + ex.Message);
                }
            }
        }

        private async void Delete_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is PreSale ps)
            {
                if (MessageBox.Show($"¿Eliminar la pre-venta de {ps.ClientName}?", "Confirmar", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    await _preSaleService.DeletePreSaleAsync(ps.Id);
                    LoadData();
                }
            }
        }
    }
}

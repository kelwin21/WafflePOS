using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class StockReportView : UserControl
    {
        private readonly ProductService _productService = new ProductService();
        private readonly PrinterService _printerService = new PrinterService();

        public StockReportView()
        {
            InitializeComponent();
            LoadData();
        }

        private async void LoadData()
        {
            try
            {
                DGStock.ItemsSource = await _productService.GetAllProductsAsync(1);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar inventario: " + ex.Message);
            }
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            var products = DGStock.ItemsSource as IEnumerable<Product>;
            if (products != null)
            {
                try
                {
                    _printerService.PrintStockReport(products);
                    MessageBox.Show("Reporte enviado a la impresora.");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al imprimir: " + ex.Message);
                }
            }
        }
    }
}

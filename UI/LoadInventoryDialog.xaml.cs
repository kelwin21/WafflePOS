using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class LoadInventoryDialog : Window
    {
        private readonly ProductService _productService = new ProductService();
        private readonly InventoryService _invService = new InventoryService();
        private System.Collections.Generic.List<Provider> _allProviders = new System.Collections.Generic.List<Provider>();
        public ObservableCollection<StockDetailModel> EntryItems { get; set; } = new ObservableCollection<StockDetailModel>();

        public LoadInventoryDialog(List<StockDetailModel> pendingItems = null)
        {
            InitializeComponent();
            if (pendingItems != null)
            {
                foreach (var item in pendingItems) EntryItems.Add(item);
            }
            EntryGrid.ItemsSource = EntryItems;
            LoadProviders();

            EntryItems.CollectionChanged += (s, e) =>
            {
                InventoryPersistenceService.SavePendingLoad(EntryItems.ToList());
                UpdateSummary();
            };
        }

        private async void LoadProviders()
        {
            var p = await _invService.GetProvidersAsync(1);
            _allProviders = p.ToList();
            ProviderComboBox.ItemsSource = _allProviders;
        }

        private async void ProductComboBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Tab)
                return;

            if (e.Key == Key.Enter)
            {
                if (ProductComboBox.SelectedItem != null)
                {
                    QtyBox.Focus();
                    ProductComboBox.IsDropDownOpen = false;
                }
                return;
            }

            if (ProductComboBox.Text.Length >= 2)
            {
                var txt = ProductComboBox.Text;
                var editor = ProductComboBox.Template?.FindName("PART_EditableTextBox", ProductComboBox) as TextBox;
                var caretIndex = editor?.CaretIndex ?? txt.Length;

                var products = await _productService.SearchProductsAsync(txt, 1);
                ProductComboBox.ItemsSource = products;
                ProductComboBox.SelectedItem = null; // Evitar selección automática
                ProductComboBox.IsDropDownOpen = true;

                ProductComboBox.Text = txt;
                if (editor != null) editor.CaretIndex = caretIndex;
            }
        }

        // Cargar precio de venta automáticamente al seleccionar un producto existente
        private void ProductComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ProductComboBox.SelectedItem is Product p && !string.IsNullOrWhiteSpace(p.PriceSale))
            {
                SalePriceBox.Text = p.PriceSale.Trim();
            }
        }

        // Filtro de proveedores: mostrar coincidencias mientras se escribe
        private void ProviderComboBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Tab || e.Key == Key.Enter)
                return;

            var txt = ProviderComboBox.Text;
            if (string.IsNullOrWhiteSpace(txt))
            {
                ProviderComboBox.ItemsSource = _allProviders;
            }
            else
            {
                var filtered = _allProviders
                    .Where(p => p.Nombre.IndexOf(txt, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
                ProviderComboBox.ItemsSource = filtered;
            }

            ProviderComboBox.IsDropDownOpen = true;
        }

        // Agregar un nuevo proveedor
        private async void AddProvider_Click(object sender, RoutedEventArgs e)
        {
            var editor = ProviderComboBox.Template?.FindName("PART_EditableTextBox", ProviderComboBox) as TextBox;
            string name = editor?.Text ?? ProviderComboBox.Text;

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Escriba el nombre del nuevo proveedor.", "Nuevo Proveedor", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            name = name.Trim();
            // Si ya existe en la lista, solo seleccionarlo
            var existing = _allProviders.FirstOrDefault(p => string.Equals(p.Nombre, name, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                ProviderComboBox.SelectedItem = existing;
                return;
            }

            try
            {
                ulong id = await _invService.CreateProviderAsync(name, 1);
                var newProvider = new Provider { Id = id, Nombre = name };
                _allProviders.Add(newProvider);
                _allProviders = _allProviders
                    .OrderBy(p => string.Equals(p.Nombre, "N/A", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(p => p.Nombre)
                    .ToList();
                ProviderComboBox.ItemsSource = _allProviders;
                ProviderComboBox.SelectedItem = newProvider;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al crear el proveedor: " + ex.Message);
            }
        }

        private void AddItem_Click(object sender, RoutedEventArgs e)
        {
            string productName = "";
            ulong productId = 0;

            if (ProductComboBox.SelectedItem is Product p)
            {
                productId = p.Id;
                productName = p.Name;
            }
            else if (!string.IsNullOrWhiteSpace(ProductComboBox.Text))
            {
                // Producto nuevo
                productId = 0;
                productName = ProductComboBox.Text;
            }

            if (!string.IsNullOrEmpty(productName) && 
                int.TryParse(QtyBox.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out int qty) &&
                decimal.TryParse(BuyPriceBox.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal buy) &&
                decimal.TryParse(SalePriceBox.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal sale) &&
                ProviderComboBox.SelectedItem is Provider provider)
            {
                EntryItems.Add(new StockDetailModel {
                    IdProduct = productId,
                    ProductName = productName,
                    Quantity = qty,
                    PriceBuy = buy,
                    PriceSale = sale,
                    IdProvider = (int)provider.Id
                });

                // Limpiar campos
                ProductComboBox.SelectedItem = null;
                ProductComboBox.Text = "";
                QtyBox.Clear();
                BuyPriceBox.Clear();
                SalePriceBox.Clear();
                ProductComboBox.Focus();
            }
            else
            {
                MessageBox.Show("Por favor complete todos los campos correctamente.");
            }
        }

        private void RemoveItem_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is StockDetailModel item)
                EntryItems.Remove(item);
        }

        private void UpdateSummary()
        {
            decimal totalBuy = EntryItems.Sum(i => i.PriceBuy * i.Quantity);
            decimal totalSale = EntryItems.Sum(i => i.PriceSale * i.Quantity);
            decimal profit = totalSale - totalBuy;

            TotalBuyText.Text = $"$ {totalBuy:N0}";
            TotalSaleText.Text = $"$ {totalSale:N0}";
            TotalProfitText.Text = $"$ {profit:N0}";
        }

        private async void Process_Click(object sender, RoutedEventArgs e)
        {
            if (!EntryItems.Any()) return;

            try
            {
                var headerId = await _invService.CreateStockHeaderAsync("Carga desde Escritorio", 1);
                await _invService.ProcessInventoryEntryAsync(headerId, EntryItems.ToList(), 1);
                
                InventoryPersistenceService.ClearPendingLoad();
                MessageBox.Show("Inventario cargado exitosamente.");
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al procesar inventario: " + ex.Message);
            }
        }
    }
}

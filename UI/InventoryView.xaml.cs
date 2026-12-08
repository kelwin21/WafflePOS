using System.Windows.Controls;
using System.Windows.Input;
using ArcangelPos.Services;
using ArcangelPos.Models;
using System.Windows;
using System;

namespace ArcangelPos.UI
{
    public partial class InventoryView : UserControl
    {
        private readonly ProductService _productService = new ProductService();
        private System.Collections.Generic.List<Product> _allProducts = new();

        public InventoryView()
        {
            InitializeComponent();
            LoadInventory();
            CheckPendingLoad();
        }

        private void CheckPendingLoad()
        {
            bool hasPending = InventoryPersistenceService.HasPendingLoad();
            PendingLoadPanel.Visibility = hasPending ? Visibility.Visible : Visibility.Collapsed;
            BtnLoadNew.IsEnabled = !hasPending;
        }

        private async void LoadInventory()
        {
            var products = await _productService.GetAllProductsAsync(1);
            _allProducts = System.Linq.Enumerable.ToList(products);
            ApplyFilters();
        }

        private void ApplyFilters()
        {
            if (_allProducts == null || InventoryGrid == null) return;
            System.Collections.Generic.IEnumerable<Product> filtered = _allProducts;

            string search = SearchBox?.Text?.Trim() ?? "";
            if (!string.IsNullOrEmpty(search))
            {
                filtered = System.Linq.Enumerable.Where(filtered, p =>
                    (p.Name != null && p.Name.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                    (p.Category != null && p.Category.Contains(search, StringComparison.OrdinalIgnoreCase)));
            }

            if (CategoryFilterCombo?.SelectedItem is ComboBoxItem catItem)
            {
                string cat = catItem.Content?.ToString() ?? "Todas";
                if (cat != "Todas")
                {
                    filtered = System.Linq.Enumerable.Where(filtered, p =>
                        string.Equals(p.Category, cat, StringComparison.OrdinalIgnoreCase));
                }
            }

            if (LowStockOnlyCheck?.IsChecked == true)
            {
                filtered = System.Linq.Enumerable.Where(filtered, p => p.IsLowStock);
            }

            InventoryGrid.ItemsSource = System.Linq.Enumerable.ToList(filtered);
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            ApplyFilters();
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilters();
        }

        private async void NewProduct_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new ProductEditDialog(null);
            if (dlg.ShowDialog() == true)
            {
                await _productService.CreateProductAsync(dlg.Product);
                LoadInventory();
            }
        }

        private void SearchBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Tab)
                return;

            ApplyFilters();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            LoadInventory();
            CheckPendingLoad();
        }

        private void LoadInventory_Click(object sender, RoutedEventArgs e)
        {
            if (InventoryPersistenceService.HasPendingLoad())
            {
                MessageBox.Show("Usted ya tiene un cargue pendiente. Debe completarlo o cancelarlo antes de iniciar uno nuevo.");
                return;
            }

            var dlg = new LoadInventoryDialog();
            if (dlg.ShowDialog() == true)
            {
                LoadInventory();
            }
            CheckPendingLoad();
        }

        private void ContinueLoad_Click(object sender, RoutedEventArgs e)
        {
            var pending = InventoryPersistenceService.LoadPendingLoad();
            var dlg = new LoadInventoryDialog(pending);
            if (dlg.ShowDialog() == true)
            {
                LoadInventory();
            }
            CheckPendingLoad();
        }

        private void CancelLoad_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("¿Está seguro que desea cancelar el cargue actual? Se perderán todos los ítems agregados.", "Confirmar", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                InventoryPersistenceService.ClearPendingLoad();
                CheckPendingLoad();
            }
        }

        private async void InventoryGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditAction == DataGridEditAction.Commit && e.Row.Item is Product p)
            {
                // El valor nuevo está en el TextBox del editor
                if (e.EditingElement is TextBox tb && int.TryParse(tb.Text, out int newQty))
                {
                    if (p.Quantity == newQty) return; // No hay cambios

                    bool success = await _productService.UpdateStockAsync(p.Id, newQty);
                    if (success)
                    {
                        // Actualizar localmente para mostrar el cambio sin recargar todo
                        p.QuantityOld = p.Quantity;
                        p.Quantity = newQty;
                    }
                    else
                    {
                        MessageBox.Show("Error al actualizar el stock en la base de datos.");
                        LoadInventory(); // Recargar para revertir el cambio visual fallido
                    }
                }
            }
        }

        private async void FixNegatives_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("¿Poner en cero todos los productos con stock negativo?", "Corregir Negativos", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            try
            {
                int corrected = await _productService.UpdateNegativeStocksToZeroAsync(1);
                MessageBox.Show($"{corrected} producto(s) con stock negativo fueron puestos en cero.", "Corregido", MessageBoxButton.OK, MessageBoxImage.Information);
                LoadInventory();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al corregir los negativos: " + ex.Message);
            }
        }

        private async void EditProduct_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Product p)
            {
                var dlg = new ProductEditDialog(p);
                dlg.Owner = Window.GetWindow(this);
                if (dlg.ShowDialog() == true)
                {
                    bool success = await _productService.UpdateProductAsync(p);
                    if (success)
                    {
                        MessageBox.Show("Producto actualizado correctamente.");
                        LoadInventory(); // Recargar para ver cambios
                    }
                    else
                    {
                        MessageBox.Show("Error al actualizar el producto.");
                    }
                }
            }
        }
    }
}

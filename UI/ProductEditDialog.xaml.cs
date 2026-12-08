using System;
using System.Windows;
using ArcangelPos.Models;

namespace ArcangelPos.UI
{
    public partial class ProductEditDialog : Window
    {
        public Product Product { get; private set; }
        public bool IsNew { get; private set; }

        public ProductEditDialog(Product? product = null)
        {
            InitializeComponent();
            IsNew = product == null;

            if (IsNew)
            {
                Title = "Nuevo Producto";
                TitleText.Text = "NUEVO PRODUCTO";
                Product = new Product { IdStore = 1, Quantity = 0, MinStock = 5, Category = "Waffles" };
                CategoryCombo.Text = "Waffles";
                PriceBox.Text = "0";
                CostBox.Text = "0";
                StockBox.Text = "0";
                MinStockBox.Text = "5";
                StockNoteText.Visibility = Visibility.Collapsed;
            }
            else
            {
                Title = "Editar Producto";
                TitleText.Text = "EDITAR DETALLES DEL PRODUCTO";
                Product = product!;
                NameBox.Text = Product.Name;
                CategoryCombo.Text = string.IsNullOrWhiteSpace(Product.Category) ? "Otros" : Product.Category;
                PriceBox.Text = Product.PriceSale;
                CostBox.Text = Product.CostPrice.ToString("0.##");
                StockBox.Text = Product.Quantity.ToString();
                StockBox.IsReadOnly = true;
                StockBox.Opacity = 0.7;
                MinStockBox.Text = Product.MinStock.ToString();
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                MessageBox.Show("El nombre es obligatorio.");
                return;
            }

            if (!decimal.TryParse(PriceBox.Text, out _))
            {
                MessageBox.Show("El precio de venta debe ser un número válido.");
                return;
            }

            decimal.TryParse(CostBox.Text, out decimal cost);
            int.TryParse(MinStockBox.Text, out int minStock);
            int.TryParse(StockBox.Text, out int stock);

            Product.Name = NameBox.Text.Trim();
            Product.Category = string.IsNullOrWhiteSpace(CategoryCombo.Text) ? "Otros" : CategoryCombo.Text.Trim();
            Product.PriceSale = PriceBox.Text.Trim();
            Product.CostPrice = cost;
            Product.MinStock = minStock > 0 ? minStock : 5;
            if (IsNew)
            {
                Product.Quantity = stock;
            }

            DialogResult = true;
            Close();
        }
    }
}

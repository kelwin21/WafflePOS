using System.Windows;
using ArcangelPos.Models;

namespace ArcangelPos.UI
{
    public partial class ProductEditDialog : Window
    {
        public Product Product { get; private set; }

        public ProductEditDialog(Product product)
        {
            InitializeComponent();
            Product = product;
            
            NameBox.Text = product.Name;
            PriceBox.Text = product.PriceSale;
            StockBox.Text = product.Quantity.ToString();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                MessageBox.Show("El nombre es obligatorio.");
                return;
            }

            Product.Name = NameBox.Text;
            Product.PriceSale = PriceBox.Text;

            DialogResult = true;
            Close();
        }
    }
}

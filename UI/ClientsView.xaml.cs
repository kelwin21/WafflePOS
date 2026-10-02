using System.Windows.Controls;
using System.Windows.Input;
using ArcangelPos.Services;
using System.Windows;
using ArcangelPos.Models;

namespace ArcangelPos.UI
{
    public partial class ClientsView : UserControl
    {
        private readonly ClientService _clientService = new ClientService();

        public ClientsView()
        {
            InitializeComponent();
            LoadClients();
        }

        private async void LoadClients()
        {
            var clients = await _clientService.GetAllClientsAsync();
            ClientsGrid.ItemsSource = clients;
        }

        private async void SearchBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                var clients = await _clientService.SearchClientsAsync(SearchBox.Text);
                ClientsGrid.ItemsSource = clients;
            }
        }

        private void NewClient_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Formulario de nuevo cliente en construcción...");
        }

        private void EditClient_Click(object sender, RoutedEventArgs e)
        {
            if (ClientsGrid.SelectedItem is Client client)
            {
                MessageBox.Show($"Editando cliente: {client.Nombres}");
            }
        }
    }
}

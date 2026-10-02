using System.Windows;
using ArcangelPos.Models;
using ArcangelPos.Services;
using System;

namespace ArcangelPos.UI
{
    public partial class ClientDialog : Window
    {
        private readonly ClientService _clientService = new ClientService();
        public Client CreatedClient { get; private set; }

        public ClientDialog()
        {
            InitializeComponent();
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(DocBox.Text) || string.IsNullOrWhiteSpace(NameBox.Text))
            {
                MessageBox.Show("Documento y Nombre son requeridos.");
                return;
            }

            var client = new Client
            {
                Documento = DocBox.Text,
                Nombres = NameBox.Text.ToUpper(),
                Telefono = PhoneBox.Text,
                Correo = EmailBox.Text ?? "N/A",
                Direccion = "N/A"
            };

            try
            {
                bool success = await _clientService.SaveClientAsync(client);
                if (success)
                {
                    // Obtener el ID generado (o buscarlo por documento)
                    var search = await _clientService.SearchClientsAsync(client.Documento);
                    CreatedClient = System.Linq.Enumerable.FirstOrDefault(search);
                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al guardar cliente: " + ex.Message);
            }
        }
    }
}

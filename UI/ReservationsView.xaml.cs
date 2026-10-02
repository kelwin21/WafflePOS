using System.Windows.Controls;
using ArcangelPos.Services;
using ArcangelPos.Models;
using System.Windows;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;

namespace ArcangelPos.UI
{
    public partial class ReservationsView : UserControl
    {
        private readonly ReservationService _resService = new ReservationService();
        private List<Reservation> _allReservations = new List<Reservation>();
        private ObservableCollection<Reservation> _filteredReservations = new ObservableCollection<Reservation>();

        public ReservationsView()
        {
            InitializeComponent();
            ReservationsGrid.ItemsSource = _filteredReservations;
            LoadReservations();
        }

        private async void LoadReservations()
        {
            var res = await _resService.GetActiveReservationsAsync(1);
            _allReservations = res.ToList();
            ApplyFilter();
        }

        private void StatusFilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (_allReservations == null) return;

            string term = FilterBox?.Text?.ToLower() ?? "";
            int statusIndex = StatusFilterComboBox?.SelectedIndex ?? 0;

            var filtered = _allReservations.Where(r => 
                (r.Id.ToString().Contains(term) || 
                 (r.ClientName != null && r.ClientName.ToLower().Contains(term)) || 
                 (r.ClientPhone != null && r.ClientPhone.Contains(term))) &&
                (statusIndex switch
                {
                    1 => r.RemainingDays >= 0 && r.RemainingDays <= 5, // Próximos a vencer (5 días o menos)
                    2 => r.RemainingDays < 0,                          // Vencidos
                    _ => true                                          // Todos
                })
            ).ToList();

            _filteredReservations.Clear();
            foreach (var r in filtered) _filteredReservations.Add(r);
            if (SelectAllCheckBox != null) SelectAllCheckBox.IsChecked = false;
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            bool isChecked = SelectAllCheckBox.IsChecked ?? false;
            foreach (var r in _filteredReservations)
            {
                r.IsSelected = isChecked;
            }
        }

        private void BulkKeep_Click(object sender, RoutedEventArgs e)
        {
            var selected = _filteredReservations.Where(r => r.IsSelected).ToList();
            if (!selected.Any())
            {
                MessageBox.Show("Por favor seleccione al menos un apartado.", "Acción Masiva", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            foreach (var r in selected)
            {
                r.IsSelected = false;
            }
            if (SelectAllCheckBox != null) SelectAllCheckBox.IsChecked = false;
            MessageBox.Show($"Se conservan {selected.Count} apartado(s) sin modificaciones.", "Acción Masiva Completa", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BulkExtend_Click(object sender, RoutedEventArgs e)
        {
            var selected = _filteredReservations.Where(r => r.IsSelected).ToList();
            if (!selected.Any())
            {
                MessageBox.Show("Por favor seleccione al menos un apartado.", "Acción Masiva", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new InputDialog($"Ampliación masiva ({selected.Count} apartados):\n¿Cuántos días desea adicionar a la fecha de vencimiento?", "30");
            dlg.Owner = Window.GetWindow(this);
            if (dlg.ShowDialog() == true && int.TryParse(dlg.InputText, out int extraDays) && extraDays > 0)
            {
                int successCount = 0;
                foreach (var r in selected)
                {
                    DateTime baseDate = r.DateVencimiento.HasValue && r.DateVencimiento.Value > DateTime.Today 
                        ? r.DateVencimiento.Value 
                        : DateTime.Today;
                    DateTime newVenc = baseDate.AddDays(extraDays);
                    
                    bool success = await _resService.UpdateReservationVencimientoAsync(r.Id, newVenc);
                    if (success) successCount++;
                }

                MessageBox.Show($"Se ampliaron {successCount} de {selected.Count} apartados por {extraDays} días adicionales.", "Ampliación Masiva Exitosal", MessageBoxButton.OK, MessageBoxImage.Information);
                LoadReservations();
            }
        }

        private async void BulkCancel_Click(object sender, RoutedEventArgs e)
        {
            var selected = _filteredReservations.Where(r => r.IsSelected).ToList();
            if (!selected.Any())
            {
                MessageBox.Show("Por favor seleccione al menos un apartado.", "Acción Masiva", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show($"¿Está seguro que desea CANCELAR MASIVAMENTE {selected.Count} apartado(s)?\n\n- Los productos volverán al inventario.\n- El dinero cobrado NO será devuelto.", "Confirmar Cancelación Masiva", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm == MessageBoxResult.Yes)
            {
                int successCount = 0;
                foreach (var r in selected)
                {
                    bool success = await _resService.CancelReservationAsync(r.Id);
                    if (success) successCount++;
                }

                MessageBox.Show($"Se cancelaron {successCount} de {selected.Count} apartado(s) correctamente.", "Cancelación Masiva Completa", MessageBoxButton.OK, MessageBoxImage.Information);
                LoadReservations();
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            LoadReservations();
        }

        private async void ReservationsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (ReservationsGrid.SelectedItem is Reservation res)
                {
                    var details = await _resService.GetReservationDetailsAsync(res.Id);
                    DetailsGrid.ItemsSource = details;
                }
                else
                {
                    DetailsGrid.ItemsSource = null;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar detalles: " + ex.Message);
            }
        }

        private async void Complete_Click(object sender, RoutedEventArgs e)
        {
            if (ReservationsGrid.SelectedItem is Reservation res)
            {
                var details = await _resService.GetReservationDetailsAsync(res.Id);
                
                if (Window.GetWindow(this) is MainWindow mainWindow)
                {
                    var salesView = new SalesView();
                    salesView.LoadFromReservation(res, details);
                    mainWindow.MainContent.Children.Clear();
                    mainWindow.MainContent.Children.Add(salesView);
                }
            }
        }

        private readonly PrinterService _printerService = new PrinterService();
        
        private async void Reprint_Click(object sender, RoutedEventArgs e)
        {
            if (ReservationsGrid.SelectedItem is Reservation res)
            {
                try
                {
                    var details = await _resService.GetReservationDetailsAsync(res.Id);
                    var payments = await _resService.GetReservationPaymentsAsync(res.Id);
                    _printerService.PrintReservationTicket(res, details, payments);
                    MessageBox.Show("Comprobante enviado a la impresora.");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al imprimir: " + ex.Message);
                }
            }
            else
            {
                MessageBox.Show("Seleccione un apartado de la lista.");
            }
        }
        private async void Renovar_Click(object sender, RoutedEventArgs e)
        {
            if (ReservationsGrid.SelectedItem is Reservation res)
            {
                var dlg = new InputDialog("¿Cuántos días desea agregar al apartado?", "30");
                dlg.Owner = Window.GetWindow(this);
                if (dlg.ShowDialog() == true)
                {
                    if (int.TryParse(dlg.InputText, out int extraDays))
                    {
                        DateTime currentVenc = res.DateVencimiento ?? DateTime.Now;
                        DateTime newVenc = currentVenc.AddDays(extraDays);
                        
                        bool success = await _resService.UpdateReservationVencimientoAsync(res.Id, newVenc);
                        if (success)
                        {
                            MessageBox.Show($"Apartado renovado hasta el {newVenc:dd/MM/yyyy}");
                            LoadReservations();
                        }
                        else
                        {
                            MessageBox.Show("Error al renovar el apartado.");
                        }
                    }
                    else
                    {
                        MessageBox.Show("Por favor ingrese un número válido de días.");
                    }
                }
            }
            else
            {
                MessageBox.Show("Seleccione un apartado de la lista.");
            }
        }

        private async void Cancel_Click(object sender, RoutedEventArgs e)
        {
            if (ReservationsGrid.SelectedItem is Reservation res)
            {
                var result = MessageBox.Show($"¿Está seguro que desea CANCELAR el apartado {res.Id}?\n\nLos productos regresarán al inventario y el dinero NO se reintegrará.", "Confirmar Cancelación", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                
                if (result == MessageBoxResult.Yes)
                {
                    bool success = await _resService.CancelReservationAsync(res.Id);
                    if (success)
                    {
                        MessageBox.Show("Apartado cancelado correctamente. Productos regresados al stock.");
                        LoadReservations();
                    }
                    else
                    {
                        MessageBox.Show("Ocurrió un error al intentar cancelar el apartado.");
                    }
                }
            }
            else
            {
                MessageBox.Show("Seleccione un apartado de la lista.");
            }
        }
    }
}

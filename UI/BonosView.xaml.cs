using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class BonosView : UserControl
    {
        private readonly BonoService _bonoService = new BonoService();
        private BonoFilter _currentFilter = new BonoFilter();
        private PagedBonoResult _currentPagedResult = new PagedBonoResult();
        private bool _isInitialLoaded = false;

        public BonosView()
        {
            InitializeComponent();
            
            // Double check security
            bool isAdmin = AuthService.CurrentUser != null && 
                           (AuthService.CurrentUser.Role == "Admin" || AuthService.HasPermission("all"));
            if (!isAdmin)
            {
                MessageBox.Show("Acceso denegado. Solo los administradores pueden acceder a esta sección.");
                this.IsEnabled = false;
            }

            DpFechaInicio.SelectedDate = DateTime.Today;
            _isInitialLoaded = true;
            LoadBonos();
        }

        private async void LoadBonos()
        {
            if (!_isInitialLoaded) return;
            try
            {
                // Update filter object
                _currentFilter.SearchCode = TxtSearchCode?.Text;
                
                string selectedStatus = (CboStatusFilter?.SelectedItem as ComboBoxItem)?.Content?.ToString();
                _currentFilter.Status = selectedStatus ?? "TODOS";
                
                _currentFilter.DateFrom = DpFilterFrom?.SelectedDate;
                _currentFilter.DateTo = DpFilterTo?.SelectedDate;

                if (CboPageSize?.SelectedItem is ComboBoxItem item && int.TryParse(item.Content.ToString(), out int pageSize))
                {
                    _currentFilter.PageSize = pageSize;
                }

                _currentPagedResult = await _bonoService.GetPagedAsync(_currentFilter);
                
                DataGridBonos.ItemsSource = _currentPagedResult.Items;
                UpdatePaginationUI();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar bonos: " + ex.Message);
            }
        }

        private void UpdatePaginationUI()
        {
            int total = _currentPagedResult.TotalItems;
            int page = _currentPagedResult.Page;
            int totalPages = Math.Max(1, _currentPagedResult.TotalPages);
            int pageSize = _currentPagedResult.PageSize;

            int startItem = total == 0 ? 0 : ((page - 1) * pageSize) + 1;
            int endItem = Math.Min(total, page * pageSize);

            TxtPaginationInfo.Text = $"Mostrando {startItem} - {endItem} de {total:N0} bonos";
            TxtCurrentPage.Text = $"{page} / {totalPages}";

            BtnFirstPage.IsEnabled = page > 1;
            BtnPrevPage.IsEnabled = page > 1;
            BtnNextPage.IsEnabled = page < totalPages;
            BtnLastPage.IsEnabled = page < totalPages;
        }

        private void FilterChanged(object sender, SelectionChangedEventArgs e)
        {
            _currentFilter.Page = 1;
            LoadBonos();
        }

        private void TxtSearchCode_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                _currentFilter.Page = 1;
                LoadBonos();
            }
        }

        private void BtnFilter_Click(object sender, RoutedEventArgs e)
        {
            _currentFilter.Page = 1;
            LoadBonos();
        }

        private void BtnClearFilter_Click(object sender, RoutedEventArgs e)
        {
            TxtSearchCode.Clear();
            CboStatusFilter.SelectedIndex = 0;
            DpFilterFrom.SelectedDate = null;
            DpFilterTo.SelectedDate = null;
            _currentFilter.Page = 1;
            LoadBonos();
        }

        private void CboPageSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _currentFilter.Page = 1;
            LoadBonos();
        }

        private void BtnFirstPage_Click(object sender, RoutedEventArgs e)
        {
            _currentFilter.Page = 1;
            LoadBonos();
        }

        private void BtnPrevPage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentFilter.Page > 1)
            {
                _currentFilter.Page--;
                LoadBonos();
            }
        }

        private void BtnNextPage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentFilter.Page < _currentPagedResult.TotalPages)
            {
                _currentFilter.Page++;
                LoadBonos();
            }
        }

        private void BtnLastPage_Click(object sender, RoutedEventArgs e)
        {
            _currentFilter.Page = _currentPagedResult.TotalPages;
            LoadBonos();
        }

        private async void BtnGenerate_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Extra security check
                bool isAdmin = AuthService.CurrentUser != null && 
                               (AuthService.CurrentUser.Role == "Admin" || AuthService.HasPermission("all"));
                if (!isAdmin)
                {
                    MessageBox.Show("Acceso denegado. No tiene permisos de administrador.");
                    return;
                }

                if (!int.TryParse(TxtCantidad.Text, out int cantidad) || cantidad <= 0)
                {
                    MessageBox.Show("Por favor ingrese una cantidad válida de códigos a generar.");
                    return;
                }

                if (!decimal.TryParse(TxtValor.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal valor) || valor <= 0)
                {
                    MessageBox.Show("Por favor ingrese un valor de descuento superior a 0.");
                    return;
                }

                string tipo = (CboTipo.SelectedItem as ComboBoxItem)?.Content?.ToString();
                if (string.IsNullOrEmpty(tipo))
                {
                    MessageBox.Show("Por favor seleccione el tipo de bono.");
                    return;
                }

                if (tipo == "PORCENTAJE" && (valor <= 0 || valor > 100))
                {
                    MessageBox.Show("El porcentaje de descuento debe estar entre 1 y 100.");
                    return;
                }

                DateTime? fechaInicio = DpFechaInicio.SelectedDate;
                DateTime? fechaFin = DpFechaFin.SelectedDate;

                if (fechaInicio.HasValue && fechaFin.HasValue && fechaFin.Value < fechaInicio.Value)
                {
                    MessageBox.Show("La fecha de fin no puede ser anterior a la fecha de inicio.");
                    return;
                }

                int generated = await _bonoService.GenerateCodesAsync(cantidad, tipo, valor, fechaInicio, fechaFin);
                MessageBox.Show($"Se generaron con éxito {generated} códigos de bono legibles.");
                
                // Clear input
                TxtCantidad.Text = "1";
                TxtValor.Text = "0";
                DpFechaFin.SelectedDate = null;
                
                LoadBonos();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al generar los bonos: " + ex.Message);
            }
        }

        private async void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Bono bono)
            {
                if (bono.Status != "ACTIVO") return;

                // Security check
                bool isAdmin = AuthService.CurrentUser != null && 
                               (AuthService.CurrentUser.Role == "Admin" || AuthService.HasPermission("all"));
                if (!isAdmin)
                {
                    MessageBox.Show("Acceso denegado. No tiene permisos de administrador.");
                    return;
                }

                if (MessageBox.Show($"¿Está seguro de que desea anular el bono {bono.Codigo}?", "Confirmar Anulación", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    bool success = await _bonoService.CancelBonoAsync(bono.Id);
                    if (success)
                    {
                        MessageBox.Show("El bono ha sido anulado.");
                        LoadBonos();
                    }
                }
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Bono bono)
            {
                try
                {
                    new PrinterService().PrintBono(bono);
                    MessageBox.Show("Bono enviado a la impresora.");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al imprimir bono: " + ex.Message);
                }
            }
        }

        private void NumberValidationTextBox(object sender, TextCompositionEventArgs e)
        {
            System.Text.RegularExpressions.Regex regex = new System.Text.RegularExpressions.Regex("[^0-9]+");
            e.Handled = regex.IsMatch(e.Text);
        }
    }
}

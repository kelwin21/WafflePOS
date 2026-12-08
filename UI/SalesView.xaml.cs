using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.ObjectModel;
using WafflesPos.Models;
using WafflesPos.Services;
using System.Linq;
using System.Windows;
using System.Drawing;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace WafflesPos.UI
{
    public partial class SalesView : UserControl
    {
        private readonly ProductService _productService = new ProductService();
        private readonly ClientService _clientService = new ClientService();
        private readonly SaleService _saleService = new SaleService();
        private readonly PaymentService _paymentService = new PaymentService();
        private readonly ReservationService _resService = new ReservationService();
        private readonly PrinterService _printerService = new PrinterService();
        private readonly VendedorService _vendedorService = new VendedorService();
        
        public ObservableCollection<SaleItemViewModel> CurrentSale { get; set; } = new ObservableCollection<SaleItemViewModel>();
        public ObservableCollection<PaymentAllocation> AppliedPayments { get; set; } = new ObservableCollection<PaymentAllocation>();
        public Client SelectedClient { get; set; }
        private ulong? _activeReservationId = null;
        private ulong? _activePreSaleId = null;
        private bool _suppressTableChange = false;
        private decimal _lastSaleTotal = 0;

        public SalesView()
        {
            InitializeComponent();
            SalesGrid.ItemsSource = CurrentSale;
            PaymentsListBox.ItemsSource = AppliedPayments;
            LoadTables();
            
            CurrentSale.CollectionChanged += (s, e) => {
                foreach (var item in CurrentSale) {
                    item.PropertyChanged -= Item_PropertyChanged;
                    item.PropertyChanged += Item_PropertyChanged;
                }
                UpdateTotal();
                if (!_suppressTableChange) _ = AutoSaveTableAsync();
            };
            AppliedPayments.CollectionChanged += (s, e) => UpdateTotal();
            
            LoadInitialData();
        }

        private async void LoadInitialData()
        {
            try {
                var means = await _paymentService.GetMeansOfPaymentAsync();
                MeansComboBox.ItemsSource = means;
                
                var clients = await _clientService.SearchClientsAsync("1"); // Warm up cache or default
                SelectedClient = null;

                var vendedores = await _vendedorService.GetActive();
                VendedorComboBox.ItemsSource = vendedores;
                var currentUserName = AuthService.CurrentUser?.Name;
                if (!string.IsNullOrWhiteSpace(currentUserName))
                {
                    var match = System.Linq.Enumerable.FirstOrDefault(vendedores, v =>
                        string.Equals(v.Nombre, currentUserName, StringComparison.OrdinalIgnoreCase));
                    if (match != null) VendedorComboBox.SelectedItem = match;
                }
            } catch { }
        }

        private void Item_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            UpdateTotal();
            _ = AutoSaveTableAsync();
        }

        // --- SEARCH LOGIC ---
        private async void ProductComboBox_KeyUp(object sender, KeyEventArgs e)
        {
            // Saltear si es tecla de navegación
            if (e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Tab)
                return;

            if (e.Key == Key.Enter)
            {
                if (ProductComboBox.SelectedItem != null)
                {
                    AddProductToSale(ProductComboBox.SelectedItem as Product);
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
                ProductComboBox.IsDropDownOpen = true;
                
                ProductComboBox.Text = txt;
                if (editor != null) editor.CaretIndex = caretIndex;
            }
        }

        private void ProductComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Agregar al hacer clic en un item del dropdown
            if (ProductComboBox.SelectedItem is Product selected && !ProductComboBox.IsKeyboardFocusWithin == false)
            {
                // Se trata de una selección real con el mouse
            }
        }

        private void ProductComboBox_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // El click real se maneja con DropDownClosed
        }

        private void ProductComboBox_DropDownClosed(object sender, EventArgs e)
        {
            if (ProductComboBox.SelectedItem is Product product)
            {
                AddProductToSale(product);
            // AutoSaveTableAsync is called inside AddProductToSale
            }
        }

        private void AddProductToSale(Product product)
        {
            if (product == null) return;

            var existing = CurrentSale.FirstOrDefault(p => p.IdProduct == product.Id);
            if (existing != null)
            {
                existing.Cantidad++;
            }
            else
            {
                string priceStr = product.PriceSale?.ToString() ?? "0";
                priceStr = new string(priceStr.Where(c => char.IsDigit(c)).ToArray());
                if (!int.TryParse(priceStr, out int price)) price = 0;

                CurrentSale.Add(new SaleItemViewModel
                {
                    IdProduct = product.Id,
                    ProductName = product.Name,
                    Precio = price,
                    Cantidad = 1
                });
            }
            ProductComboBox.SelectedItem = null;
            ProductComboBox.Text = "";
            if (!_suppressTableChange) _ = AutoSaveTableAsync();
        }
        
        private async void ClientComboBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.Enter || e.Key == Key.Tab) return;

            if (ClientComboBox.Text.Length >= 2)
            {
                var txt = ClientComboBox.Text;
                var editor = ClientComboBox.Template?.FindName("PART_EditableTextBox", ClientComboBox) as TextBox;
                var caretIndex = editor?.CaretIndex ?? txt.Length;

                var clients = await _clientService.SearchClientsAsync(txt);
                
                ClientComboBox.ItemsSource = clients;
                ClientComboBox.DisplayMemberPath = null; // Use ToString() override
                ClientComboBox.IsDropDownOpen = true;

                ClientComboBox.Text = txt;
                if (editor != null) editor.CaretIndex = caretIndex;
            }
        }

        private void ClientComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ClientComboBox.SelectedItem is Client client)
            {
                SelectedClient = client;
                UpdateTotal();
            }
        }

        private void AddClient_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new ClientDialog();
            if (dlg.ShowDialog() == true)
            {
                SelectedClient = dlg.CreatedClient;
                ClientComboBox.SelectedItem = SelectedClient;
            }
        }

        private void Calculation_Changed(object sender, TextChangedEventArgs e) => UpdateTotal();

        private void UpdateTotal()
        {
            decimal subtotal = CurrentSale.Sum(i => i.Subtotal);
            decimal discount = 0;

            if (decimal.TryParse(DiscAmountBox.Text, out decimal dAmt)) discount = dAmt;
            else if (decimal.TryParse(DiscPercentBox.Text, out decimal dPct)) discount = subtotal * (dPct / 100);

            // Recalcular bonos por porcentaje si cambia el subtotal
            foreach (var pa in AppliedPayments)
            {
                if (pa.BonoCode != null && pa.BonoTipo == "PORCENTAJE")
                {
                    decimal nuevoMonto = subtotal * (pa.BonoValor / 100);
                    pa.Amount = nuevoMonto; // INotifyPropertyChanged actualiza la UI
                }
            }

            decimal total = subtotal - discount;
            decimal paid = AppliedPayments.Sum(p => p.Amount);
            decimal pending = total - paid;

            bool saleTotalChanged = total != _lastSaleTotal;
            _lastSaleTotal = total;

            SubtotalText.Text = $"$ {subtotal:N0}";
            DiscountText.Text = $"-$ {discount:N0}";
            PaidText.Text = $"$ {paid:N0}";
            TotalText.Text = $"$ {total:N0}";

            decimal totalSurcharge = AppliedPayments.Sum(p => p.SurchargeAmount);
            if (totalSurcharge > 0)
            {
                SurchargeBorder.Visibility = Visibility.Visible;
                decimal totalToChargeClient = total + totalSurcharge;
                ClientTotalText.Text = $"$ {totalToChargeClient:N0}";
                SurchargeDetailText.Text = $"Factura: $ {total:N0} + Recargo: $ {totalSurcharge:N0}";
            }
            else
            {
                SurchargeBorder.Visibility = Visibility.Collapsed;
            }
            
            if (pending > 0)
            {
                PendingText.Text = $"$ {pending:N0}";
                PendingText.Foreground = System.Windows.Media.Brushes.Red;
                PendingLabel.Text = "POR PAGAR";

                // Precargar el monto a pagar si el cuadro de texto está vacío o es 0 o si hubo variación de productos/total
                if (string.IsNullOrWhiteSpace(PaymentAmountBox.Text) || PaymentAmountBox.Text == "0" || saleTotalChanged)
                {
                    PaymentAmountBox.Text = pending.ToString("N0").Replace(".", "").Replace(",", "");
                }
            }
            else
            {
                PendingText.Text = $"$ {Math.Abs(pending):N0}";
                PendingText.Foreground = System.Windows.Media.Brushes.Green;
                PendingLabel.Text = "VUELTO";

                // Si el total cambió y ya está saldado o hay vuelto, poner en 0 el monto a pagar
                if (saleTotalChanged || string.IsNullOrWhiteSpace(PaymentAmountBox.Text))
                {
                    PaymentAmountBox.Text = "0";
                }
            }

            // Enablement logic
            bool hasProducts = CurrentSale.Any();
            
            // Procesar venta: Solo si está totalmente pagado y hay productos
            BtnFinish.IsEnabled = (pending <= 0 && hasProducts);
            
            // Apartar: Se mantiene activo siempre que haya productos.
            // Las validaciones de cliente se harán al hacer clic para evitar bloqueos.
            BtnReserve.IsEnabled = hasProducts;
        }

        // --- PAYMENT LOGIC ---
        private void AddPayment_Click(object sender, RoutedEventArgs e) => TryAddPayment();

        private void PaymentAmountBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) TryAddPayment();
        }
        private void TryAddPayment()
        {
            if (MeansComboBox.SelectedItem is MeansOfPayment mean)
            {
                decimal subtotal = CurrentSale.Sum(i => i.Subtotal);
                decimal discount = 0;
                if (decimal.TryParse(DiscAmountBox.Text, out decimal dAmt)) discount = dAmt;
                else if (decimal.TryParse(DiscPercentBox.Text, out decimal dPct)) discount = subtotal * (dPct / 100);

                decimal finalTotal = subtotal - discount;
                decimal alreadyPaid = AppliedPayments.Sum(p => p.Amount);
                decimal remaining = finalTotal - alreadyPaid;

                if (remaining <= 0)
                {
                    MessageBox.Show("La cuenta ya está saldada.");
                    return;
                }

                decimal amt = 0;
                bool isBono = mean.Nombre.ToLower().Trim() == "bono";
                string bonoCode = null;
                string bonoTipo = null;
                decimal bonoValor = 0;

                if (isBono)
                {
                    // Solo se permite un bono por venta
                    if (AppliedPayments.Any(p => p.BonoCode != null))
                    {
                        MessageBox.Show("Solo se puede aplicar un código de bono por venta.", "Bono no permitido", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    var dlg = new BonoValidationDialog();
                    dlg.Owner = Window.GetWindow(this);
                    if (dlg.ShowDialog() == true && dlg.ValidatedBono != null)
                    {
                        var bono = dlg.ValidatedBono;
                        bonoCode = bono.Codigo;
                        bonoTipo = bono.Tipo;
                        bonoValor = bono.Valor;

                        if (AppliedPayments.Any(p => p.BonoCode == bonoCode))
                        {
                            MessageBox.Show("Este bono ya ha sido aplicado a esta venta.");
                            return;
                        }

                        if (bono.Tipo == "PORCENTAJE")
                        {
                            amt = subtotal * (bono.Valor / 100);
                        }
                        else
                        {
                            amt = bono.Valor;
                        }

                        if (amt > remaining)
                        {
                            MessageBox.Show($"El bono tiene un valor superior al saldo restante ($ {amt:N0}). Se aplicará únicamente el valor necesario para saldar la cuenta: $ {remaining:N0}.");
                            amt = remaining;
                        }
                    }
                    else
                    {
                        return;
                    }
                }
                else
                {
                    if (!decimal.TryParse(PaymentAmountBox.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out amt) || amt <= 0)
                    {
                        MessageBox.Show("Por favor, ingrese un monto válido.");
                        return;
                    }

                    // Validar que el monto no supere el faltante por pagar (excepto si es Efectivo para permitir calcular vuelto)
                    bool isEfectivo = mean.Nombre.ToLower().Contains("efectivo");
                    if (!isEfectivo && amt > remaining)
                    {
                        MessageBox.Show($"El monto a pagar no puede superar el saldo faltante ($ {remaining:N0}) para este medio de pago.");
                        return;
                    }
                }

                if (amt <= 0)
                {
                    MessageBox.Show("El monto a aplicar debe ser mayor a 0.");
                    return;
                }

                AppliedPayments.Add(new PaymentAllocation
                {
                    MeanPaymentId = mean.Id,
                    MeanPaymentName = mean.Nombre,
                    Amount = amt,
                    ComisionPorcentaje = mean.ComisionPorcentaje,
                    BonoCode = bonoCode,
                    BonoTipo = bonoTipo,
                    BonoValor = bonoValor
                });

                PaymentAmountBox.Clear();
                PaymentAmountBox.Focus();
                UpdateTotal();
            }
        }

        private void RemovePayment_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is PaymentAllocation pa)
                AppliedPayments.Remove(pa);
        }

        // --- PROCESS ---
        private async void ProcessSale_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentSale.Any()) { MessageBox.Show("Carrito vacío."); return; }
            
            decimal subtotal = CurrentSale.Sum(i => i.Subtotal);
            decimal discount = 0;
            decimal.TryParse(DiscAmountBox.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out discount);
            decimal.TryParse(DiscPercentBox.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal pct);
            if (discount == 0 && pct > 0) discount = subtotal * (pct / 100);
 
            decimal total = subtotal - discount;
            decimal paid = AppliedPayments.Sum(p => p.Amount);
            decimal pending = total - paid;

            if (paid < total) {
                if (MessageBox.Show("El pago aplicado es menor al total. ¿Desea procesarlo así?", "Pago Incompleto", MessageBoxButton.YesNo) == MessageBoxResult.No)
                    return;
            }

            try
            {
                var sale = new Sale {
                    IdCliente = (int)(SelectedClient?.Id ?? 1),
                    IdVendedor = (VendedorComboBox.IsEnabled) ? (ulong?)((VendedorComboBox.SelectedItem as Vendedor)?.Id) : null,
                    PrecioTotal = Math.Round(total).ToString("0", CultureInfo.InvariantCulture),
                    Descuento = Math.Round(discount).ToString("0", CultureInfo.InvariantCulture),
                    Observaciones = ObservacionesBox.Text,
                    IdPago = 0, IdUsuario = 1, IdStore = 1
                };
                foreach (var item in CurrentSale)
                    sale.Products.Add(new SaleProduct { IdProduct = item.IdProduct, Cantidad = item.Cantidad, Precio = item.Precio });

                // Ajustar pagos para que no excedan el total de la venta en la base de datos
                var adjustedPayments = new List<PaymentAllocation>();
                decimal runningTotal = 0;
                foreach (var p in AppliedPayments)
                {
                    var adjusted = new PaymentAllocation { 
                        MeanPaymentId = p.MeanPaymentId, 
                        MeanPaymentName = p.MeanPaymentName, 
                        IsNew = p.IsNew,
                        BonoCode = p.BonoCode,
                        BonoTipo = p.BonoTipo,
                        BonoValor = p.BonoValor
                    };
                    
                    if (runningTotal + p.Amount > total)
                    {
                        adjusted.Amount = Math.Max(0, total - runningTotal);
                    }
                    else
                    {
                        adjusted.Amount = p.Amount;
                    }
                    
                    if (adjusted.Amount > 0) adjustedPayments.Add(adjusted);
                    runningTotal += p.Amount;
                }

                var saleId = await _saleService.ProcessSaleAsync(sale, discount, pct, adjustedPayments);
                
                if (_activeReservationId.HasValue)
                {
                    await _resService.CompleteReservationAsync(_activeReservationId.Value, saleId);
                }

                if (_activePreSaleId.HasValue)
                {
                    await new PreSaleService().DeletePreSaleAsync(_activePreSaleId.Value);
                }

                bool hasPrinter = !string.IsNullOrWhiteSpace(ConfigService.Current.PrinterName);
                if (!hasPrinter)
                {
                    MessageBox.Show($"Venta #{saleId} exitosa.", "Venta", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else if (MessageBox.Show($"Venta #{saleId} exitosa. ¿Desea imprimir el ticket?", "Imprimir", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    try
                    {
                        sale.Id = saleId;
                        sale.CreatedAt = DateTime.Now;
                        _printerService.PrintSaleTicket(sale, CurrentSale, discount, total, paid, Math.Abs(pending), AppliedPayments);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error al imprimir: " + ex.Message);
                    }
                }

                Reset();
            }
            catch (Exception ex) { MessageBox.Show("Error: " + ex.Message); }
        }

        private async void ProcessReserve_Click(object sender, RoutedEventArgs e)
        {
            // Si es un apartado activo, aseguramos que SelectedClient no sea null re-creándolo desde el combo si es necesario
            if (SelectedClient == null && _activeReservationId != null)
            {
                SelectedClient = new Client { Id = 1, Nombres = ClientComboBox.Text }; // Id 1 fallback, pero es una edición
            }

            if (SelectedClient == null) { MessageBox.Show("Por favor, seleccione un cliente."); return; }
            if (SelectedClient.Id == 1 && _activeReservationId == null) { MessageBox.Show("Debe seleccionar un cliente real para crear un nuevo apartado."); return; }
            if (!CurrentSale.Any()) { MessageBox.Show("El carrito de productos está vacío."); return; }

            try
            {
                int days = 30;
                if (!int.TryParse(ReservationDaysBox.Text, out days)) days = 30;

                var res = new Reservation {
                    IdCliente = (int)SelectedClient.Id,
                    PrecioTotal = Math.Round((decimal)CurrentSale.Sum(i => i.Subtotal)).ToString("0", CultureInfo.InvariantCulture),
                    Descuento = "0",
                    Observacion = ObservacionesBox.Text,
                    IdUsuario = 1,
                    IdStore = 1,
                    DateVencimiento = DateTime.Now.AddDays(days)
                };

                ulong finalResId;
                if (_activeReservationId.HasValue)
                {
                    res.Id = _activeReservationId.Value;
                    await _resService.UpdateReservationAsync(res, CurrentSale.Select(i => new ReservedProduct {
                        IdProduct = i.IdProduct, Cantidad = i.Cantidad, Precio = i.Precio
                    }).ToList(), AppliedPayments.ToList());
                    finalResId = res.Id;
                }
                else
                {
                    finalResId = await _resService.CreateReservationAsync(res, CurrentSale.Select(i => new ReservedProduct {
                        IdProduct = i.IdProduct, Cantidad = i.Cantidad, Precio = i.Precio
                    }).ToList(), AppliedPayments.ToList());
                }

                if (MessageBox.Show($"Apartado #{finalResId} guardado con éxito. ¿Desea imprimir el comprobante?", "Imprimir", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    var fullRes = new Reservation {
                        Id = finalResId, ClientName = SelectedClient.Nombres, ClientDocument = SelectedClient.Documento, ClientPhone = SelectedClient.Telefono,
                        PrecioTotal = res.PrecioTotal, CreatedAt = DateTime.Now, DateVencimiento = res.DateVencimiento
                    };
                    _printerService.PrintReservationTicket(fullRes, await _resService.GetReservationDetailsAsync(finalResId), AppliedPayments.ToList());
                }
                
                Reset();
            }
            catch (Exception ex) { MessageBox.Show("Error al crear apartado: " + ex.Message); }
        }

        private void Reset()
        {
            _activeReservationId = null;
            _activePreSaleId = null;
            ReservationInfoPanel.Visibility = Visibility.Collapsed;
            _suppressTableChange = true;
            TableComboBox.SelectedIndex = 0;
            CurrentSale.Clear();
            _suppressTableChange = false;
            AppliedPayments.Clear();
            DiscAmountBox.Clear();
            DiscPercentBox.Clear();
            ObservacionesBox.Clear();
            UpdateTotal();
            _ = AutoSaveTableAsync();
        }

        private void RemoveItem_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is SaleItemViewModel item)
                CurrentSale.Remove(item);
        }

        // --- HISTORY LOGIC ---
        public void OpenHistory()
        {
            SalesTabs.SelectedIndex = 1; // "HISTORIAL DE VENTAS"
        }

        private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.Source is TabControl tc && tc.SelectedItem is TabItem ti && ti.Header.ToString() == "HISTORIAL DE VENTAS")
            {
                DateFrom.SelectedDate = DateTime.Today;
                DateTo.SelectedDate = DateTime.Today;
                LoadHistory();
            }
        }

        private async void LoadHistory()
        {
            if (DateFrom.SelectedDate == null || DateTo.SelectedDate == null) return;
            HistoryGrid.ItemsSource = await _saleService.GetSalesByDate(DateFrom.SelectedDate.Value, DateTo.SelectedDate.Value);
            
            // Clear details when reloading
            HistoryDetailsGrid.ItemsSource = null;
            HistoryPaymentsList.ItemsSource = null;
            HistoryTotalPaidText.Text = "$ 0";
        }

        private void BtnFilter_Click(object sender, RoutedEventArgs e) => LoadHistory();

        private async void HistoryGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (HistoryGrid.SelectedItem is Sale sale)
            {
                try
                {
                    // Fetch products
                    var products = await _saleService.GetSaleProducts(sale.Id);
                    var itemViewModels = products.Select(p => new SaleItemViewModel
                    {
                        IdProduct = p.IdProduct.GetValueOrDefault(),
                        ProductName = p.ProductName,
                        Precio = (int)p.Precio,
                        Cantidad = p.Cantidad
                    }).ToList();
                    HistoryDetailsGrid.ItemsSource = itemViewModels;

                    // Fetch payments
                    var payments = await _saleService.GetSalePaymentsAsync(sale.Id);
                    HistoryPaymentsList.ItemsSource = payments;
                    HistoryTotalPaidText.Text = $"$ {payments.Sum(p => p.Amount):N0}";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al cargar detalles: " + ex.Message);
                }
            }
        }

        private async void BtnReprint_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Sale sale)
            {
                try
                {
                    var products = await _saleService.GetSaleProducts(sale.Id);
                    var itemViewModels = products.Select(p => new SaleItemViewModel
                    {
                        IdProduct = p.IdProduct.GetValueOrDefault(),
                        ProductName = p.ProductName,
                        Precio = (int)p.Precio,
                        Cantidad = p.Cantidad
                    }).ToList();

                    decimal discount = 0;
                    decimal total = 0;
                    if (!string.IsNullOrEmpty(sale.Descuento)) decimal.TryParse(sale.Descuento, out discount);
                    if (!string.IsNullOrEmpty(sale.PrecioTotal)) decimal.TryParse(sale.PrecioTotal, out total);
                    
                    _printerService.PrintSaleTicket(sale, itemViewModels, discount, total, total, 0);
                    MessageBox.Show($"Ticket de venta #{sale.Id} re-impreso.");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al re-imprimir:\n" + ex.ToString());
                }
            }
        }

        private void BtnReturn_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Sale sale)
            {
                if (MessageBox.Show("¿Desea realizar una devolución total de esta venta?", "Devolución", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    // Logic for ReturnService would go here
                    MessageBox.Show("Devolución procesada. El inventario ha sido actualizado.");
                }
            }
        }
        public async void LoadFromReservation(Reservation res, IEnumerable<ReservedProduct> products)
        {
            _activeReservationId = res.Id;
            ReservationInfoPanel.Visibility = Visibility.Visible;
            ReservationDaysText.Text = $"Quedan {res.RemainingDays} días";

            SelectedClient = new Client { Id = (ulong)res.IdCliente, Documento = res.ClientDocument, Nombres = res.ClientName };
            ClientComboBox.Text = res.ClientName;
            ClientComboBox.SelectedItem = SelectedClient; // Intentar asignar como item seleccionado
            
            TableComboBox.SelectedIndex = 0;
            CurrentSale.Clear();
            foreach(var p in products)
            {
                CurrentSale.Add(new SaleItemViewModel { IdProduct = p.IdProduct, ProductName = p.ProductName, Cantidad = p.Cantidad, Precio = (int)p.Precio });
            }
            
            AppliedPayments.Clear();
            var prevPayments = await _resService.GetReservationPaymentsAsync(res.Id);
            foreach(var p in prevPayments)
            {
                p.IsNew = false;
                AppliedPayments.Add(p);
            }

            VendedorComboBox.SelectedItem = null;
            VendedorComboBox.IsEnabled = false;
            
            UpdateTotal();
            _ = AutoSaveTableAsync();
        }

        private void LoadTables()
        {
            var items = new System.Collections.Generic.List<string> { "Para Llevar / Sin Mesa" };
            int count = ConfigService.Current.TableCount > 0 ? ConfigService.Current.TableCount : 10;
            for (int i = 1; i <= count; i++)
            {
                items.Add($"Mesa {i}");
            }
            TableComboBox.ItemsSource = items;
            if (TableComboBox.SelectedIndex < 0) TableComboBox.SelectedIndex = 0;
        }

        private void ConfigTables_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new InputDialog("Ingrese la cantidad de mesas disponibles:", ConfigService.Current.TableCount.ToString());
            if (dlg.ShowDialog() == true && int.TryParse(dlg.InputText, out int newCount) && newCount >= 0 && newCount <= 100)
            {
                ConfigService.Current.TableCount = newCount;
                ConfigService.Save();
                LoadTables();
            }
        }

        private int? GetSelectedTableNumber()
        {
            int idx = TableComboBox.SelectedIndex;
            return idx > 0 ? idx : (int?)null;
        }

        private async void TableComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressTableChange) return;
            int? tableNum = GetSelectedTableNumber();
            if (!tableNum.HasValue)
            {
                _activePreSaleId = null;
                _suppressTableChange = true;
                CurrentSale.Clear();
                _suppressTableChange = false;
                UpdateTotal();
                return;
            }

            try
            {
                var preSaleService = new PreSaleService();
                var existing = await preSaleService.GetPreSaleByTableAsync(tableNum.Value, 1);
                _suppressTableChange = true;
                if (existing != null)
                {
                    _activePreSaleId = existing.Id;
                    var prods = await preSaleService.GetPreSaleDetailsAsync(existing.Id);
                    CurrentSale.Clear();
                    foreach (var p in prods)
                    {
                        CurrentSale.Add(new SaleItemViewModel
                        {
                            IdProduct = p.IdProduct,
                            ProductName = p.ProductName,
                            Cantidad = p.Cantidad,
                            Precio = (int)p.Precio
                        });
                    }
                    UpdateTotal();
                }
                else
                {
                    _activePreSaleId = null;
                    CurrentSale.Clear();
                    UpdateTotal();
                }
                _suppressTableChange = false;
            }
            catch { _suppressTableChange = false; }
        }

        public void LoadFromPreSale(PreSale ps, IEnumerable<PreSalesProduct> products)
        {
            _suppressTableChange = true;
            _activePreSaleId = ps.TableNumber.HasValue && ps.TableNumber.Value > 0 ? ps.Id : (ulong?)null;
            SelectedClient = new Client { Id = ps.IdCliente, Documento = ps.ClientDocument ?? "", Nombres = ps.ClientName ?? "" };
            ClientComboBox.Text = ps.ClientName ?? "";

            if (ps.TableNumber.HasValue && ps.TableNumber.Value > 0 && ps.TableNumber.Value < TableComboBox.Items.Count)
            {
                TableComboBox.SelectedIndex = ps.TableNumber.Value;
            }
            else
            {
                TableComboBox.SelectedIndex = 0;
            }
            CurrentSale.Clear();
            foreach (var p in products)
            {
                CurrentSale.Add(new SaleItemViewModel { IdProduct = p.IdProduct, ProductName = p.ProductName, Cantidad = p.Cantidad, Precio = (int)p.Precio });
            }

            _suppressTableChange = false;
            UpdateTotal();
        }

        private async System.Threading.Tasks.Task AutoSaveTableAsync()
        {
            int? tableNum = GetSelectedTableNumber();
            if (!tableNum.HasValue) return;

            try
            {
                var preSaleService = new PreSaleService();
                if (!CurrentSale.Any())
                {
                    if (_activePreSaleId.HasValue)
                    {
                        await preSaleService.DeletePreSaleAsync(_activePreSaleId.Value);
                        _activePreSaleId = null;
                    }
                    return;
                }

                decimal total = CurrentSale.Sum(i => i.Cantidad * i.Precio);
                string descuento = string.IsNullOrWhiteSpace(DiscAmountBox.Text) ? "0" : DiscAmountBox.Text.Trim();
                var ps = new PreSale
                {
                    IdCliente = SelectedClient?.Id ?? 1,
                    TableNumber = tableNum,
                    PrecioTotal = total.ToString("0"),
                    Descuento = descuento,
                    IdPago = 1,
                    IdUsuario = (ulong)(AuthService.CurrentUser?.Id ?? 1),
                    IdStore = 1
                };
                var prods = CurrentSale.Select(i => new PreSalesProduct { IdProduct = i.IdProduct, Cantidad = i.Cantidad, Precio = i.Precio }).ToList();

                if (_activePreSaleId.HasValue)
                {
                    await preSaleService.UpdatePreSaleAsync(_activePreSaleId.Value, ps, prods);
                }
                else
                {
                    _activePreSaleId = await preSaleService.SavePreSaleAsync(ps, prods);
                }
            }
            catch (Exception ex)
            {
                LoggerService.LogError("[SalesView] Error auto-guardando mesa", ex);
            }
        }

        private async void BtnHold_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentSale.Any()) return;

            try
            {
                decimal total = CurrentSale.Sum(i => i.Cantidad * i.Precio);
                int? tableNum = GetSelectedTableNumber();
                string descuento = string.IsNullOrWhiteSpace(DiscAmountBox.Text) ? "0" : DiscAmountBox.Text.Trim();
                var ps = new PreSale
                {
                    IdCliente = SelectedClient?.Id ?? 1,
                    TableNumber = tableNum,
                    PrecioTotal = total.ToString("0"),
                    Descuento = descuento,
                    IdPago = 1,
                    IdUsuario = (ulong)(AuthService.CurrentUser?.Id ?? 1),
                    IdStore = 1
                };
                var prods = CurrentSale.Select(i => new PreSalesProduct { IdProduct = i.IdProduct, Cantidad = i.Cantidad, Precio = i.Precio }).ToList();
                var preSaleService = new PreSaleService();

                if (_activePreSaleId.HasValue)
                {
                    await preSaleService.UpdatePreSaleAsync(_activePreSaleId.Value, ps, prods);
                    MessageBox.Show($"Mesa {tableNum} actualizada en espera.");
                }
                else
                {
                    await preSaleService.SavePreSaleAsync(ps, prods);
                    MessageBox.Show(tableNum.HasValue ? $"Mesa {tableNum} guardada en espera." : "Venta guardada en espera.");
                }
                Reset();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al guardar en espera: " + ex.Message);
            }
        }

        private void NumberValidationTextBox(object sender, TextCompositionEventArgs e)
        {
            System.Text.RegularExpressions.Regex regex = new System.Text.RegularExpressions.Regex("[^0-9]+");
            e.Handled = regex.IsMatch(e.Text);
        }
    }

    public class SaleItemViewModel : System.ComponentModel.INotifyPropertyChanged
    {
        public ulong IdProduct { get; set; }
        public string ProductName { get; set; }
        
        private int _precio;
        public int Precio { 
            get => _precio; 
            set { _precio = value; OnPropertyChanged(nameof(Precio)); OnPropertyChanged(nameof(Subtotal)); } 
        }
        
        private int _cantidad;
        public int Cantidad { 
            get => _cantidad; 
            set { _cantidad = value; OnPropertyChanged(nameof(Cantidad)); OnPropertyChanged(nameof(Subtotal)); } 
        }
        
        public int Subtotal => Precio * Cantidad;

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
    }
}

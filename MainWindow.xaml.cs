using System.Windows;
using System.Windows.Input;
using ArcangelPos.Services;
using ArcangelPos.UI;

namespace ArcangelPos
{
    public partial class MainWindow : Window
    {
        private readonly CashService _cashService;
        private bool _menuCollapsed = false;

        public MainWindow()
        {
            InitializeComponent();
            _cashService = new CashService();
            SetupHotkeys();
            this.PreviewKeyDown += (s, e) => Services.HotkeyManager.ProcessKeyDown(e);
            this.Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyStoreIcon();
            ApplyPermissions();
            await CheckCashOpening();
            _ = UpdateService.CheckForUpdatesAsync(silentIfNoUpdate: true);
        }

        // Aplica el icono personalizado de la tienda (.ico) si está configurado
        private void ApplyStoreIcon()
        {
            try
            {
                var iconPath = Services.ConfigService.Current.StoreIcon;
                if (!string.IsNullOrWhiteSpace(iconPath) && System.IO.File.Exists(iconPath))
                {
                    this.Icon = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(iconPath, System.UriKind.Absolute));
                }
            }
            catch { }
        }

        private void ToggleMenu_Click(object sender, RoutedEventArgs e)
        {
            _menuCollapsed = !_menuCollapsed;

            if (_menuCollapsed)
            {
                MenuColumn.Width = new GridLength(60);
                BtnToggleMenu.ToolTip = "Expandir menú";
                TxtToggleLabel.Visibility = Visibility.Collapsed;
            }
            else
            {
                MenuColumn.Width = new GridLength(250);
                BtnToggleMenu.ToolTip = "Minimizar menú";
                TxtToggleLabel.Visibility = Visibility.Visible;
            }

            // Ocultar/mostrar los textos de los botones del menú y ajustar expanders
            SetMenuTextsVisibility(_menuCollapsed ? Visibility.Collapsed : Visibility.Visible);
        }

        private void SetMenuTextsVisibility(Visibility v)
        {
            bool isCollapsed = v == Visibility.Collapsed;

            // Textos de botones
            foreach (var txt in new[]
            {
                TxtBtnVender, TxtBtnVentasList, TxtBtnApartados,
                TxtBtnDevoluciones, TxtBtnVales, TxtBtnUsuarios, TxtBtnPreSales,
                TxtBtnTiendas, TxtBtnMediosPago, TxtBtnBonos, TxtBtnRRSS, TxtBtnRoles,
                TxtBtnInventario, TxtBtnClientes, TxtBtnEmpleados, TxtBtnStockReport,
                TxtBtnComisiones, TxtBtnCierre, TxtBtnConfig, TxtBtnSalir
            })
            {
                if (txt != null) txt.Visibility = v;
            }

            // Headers e indents de los expanders
            var expanders = new System.Windows.Controls.Expander[] { ExpOperaciones, ExpAdmin, ExpReportes };
            var innerStacks = new System.Windows.Controls.StackPanel[] { StackOperaciones, StackAdmin, StackReportes };

            for (int i = 0; i < expanders.Length; i++)
            {
                var exp = expanders[i];
                if (exp == null) continue;

                exp.IsExpanded = true;
                exp.Header = isCollapsed ? "" : exp.Tag?.ToString();
                SetExpanderHeaderVisibility(exp, !isCollapsed);
            }

            Thickness innerMargin = isCollapsed ? new Thickness(0) : new Thickness(10, 0, 0, 0);
            foreach (var stack in innerStacks)
            {
                if (stack != null) stack.Margin = innerMargin;
            }
        }

        private void SetExpanderHeaderVisibility(System.Windows.Controls.Expander exp, bool showHeader)
        {
            if (exp == null) return;
            exp.ApplyTemplate();
            var toggleButton = FindVisualChild<System.Windows.Controls.Primitives.ToggleButton>(exp);
            if (toggleButton != null)
            {
                toggleButton.Visibility = showHeader ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int childrenCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childrenCount; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                    return typedChild;

                var childOfChild = FindVisualChild<T>(child);
                if (childOfChild != null)
                    return childOfChild;
            }
            return null;
        }

        private async System.Threading.Tasks.Task CheckCashOpening()
        {
            bool isOpen = await _cashService.IsCajaOpenToday();
            if (!isOpen)
            {
                CashOpeningDialog dialog = new CashOpeningDialog();
                if (dialog.ShowDialog() != true)
                {
                    Application.Current.Shutdown();
                }
            }
        }

        private void SetupHotkeys()
        {
            Services.HotkeyManager.Register("Ventas", Key.F1, ModifierKeys.None, () => Ventas_Click(null, null));
            Services.HotkeyManager.Register("Apartados", Key.F2, ModifierKeys.None, () => Apartados_Click(null, null));
            Services.HotkeyManager.Register("Inventario", Key.F3, ModifierKeys.None, () => Inventario_Click(null, null));
            Services.HotkeyManager.Register("Clientes", Key.F4, ModifierKeys.None, () => Clientes_Click(null, null));
            Services.HotkeyManager.Register("Reportes", Key.F5, ModifierKeys.None, () => Reportes_Click(null, null));
        }

        private void ApplyPermissions()
        {
            if (AuthService.CurrentUser == null) return;

            bool isAdmin = AuthService.CurrentUser.Role == "Admin" || AuthService.HasPermission("all");
            // Módulos de Administración (Solo Admin)
            BtnConfig.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnUsuarios.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnRoles.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnTiendas.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnMediosPago.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnBonos.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnRRSS.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnComisiones.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnPreSales.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;

            // Módulos Operativos (Basados en permisos o visibles para todos los básicos)
            BtnInventario.Visibility = (isAdmin || AuthService.HasPermission("stock-list")) ? Visibility.Visible : Visibility.Collapsed;
            BtnStockReport.Visibility = (isAdmin || AuthService.HasPermission("report-stock")) ? Visibility.Visible : Visibility.Collapsed;
            
            // Los módulos básicos de ventas usualmente son visibles para todos los empleados
            BtnVender.Visibility = Visibility.Visible;
            BtnVentasList.Visibility = Visibility.Visible;
            BtnApartados.Visibility = Visibility.Visible;
            BtnClientes.Visibility = Visibility.Visible;
        }

        private void Ventas_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.SalesView());
        }

        private void VentasHistory_Click(object sender, RoutedEventArgs e)
        {
            var view = new UI.SalesView();
            MainContent.Children.Clear();
            MainContent.Children.Add(view);
            view.OpenHistory();
        }

        private void Apartados_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.ReservationsView());
        }

        private void Devoluciones_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.ReturnsView());
        }

        private void Inventario_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.InventoryView());
        }

        private void Clientes_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.ClientsView());
        }

        private void Usuarios_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.UsersView());
        }

        private void Empleados_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.EmpleadosView());
        }

        private void Vales_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.VouchersView());
        }

        private void Reportes_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.ReportsView());
        }

        private void Comisiones_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.CommissionReportView());
        }

        private void Seguridad_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.RolesPermissionsView());
        }

        private void Config_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.SettingsView());
        }

        private void Placeholder_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Este módulo estará disponible en la siguiente fase de la migración.");
        }
        private void PaymentMethods_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.PaymentMethodsView());
        }

        private void Bonos_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.BonosView());
        }
        private void Stores_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.StoresView());
        }

        private void SocialNetworks_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new UI.SocialNetworksView());
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            AuthService.Logout();
            UI.LoginWindow login = new UI.LoginWindow();
            login.Show();
            this.Close();
        }
        private void PreSales_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new PreSalesView());
        }

        private void StockReport_Click(object sender, RoutedEventArgs e)
        {
            MainContent.Children.Clear();
            MainContent.Children.Add(new StockReportView());
        }
    }
}
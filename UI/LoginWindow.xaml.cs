using System.Windows;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class LoginWindow : Window
    {
        private readonly AuthService _authService;

        public LoginWindow()
        {
            InitializeComponent();
            _authService = new AuthService();
            this.Loaded += LoginWindow_Loaded;
            this.Unloaded += LoginWindow_Unloaded;

            DbRetryService.OnConnectionStatusChanged += DbRetryService_OnConnectionStatusChanged;
        }

        private async void LoginWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await CheckDatabaseStatusAsync();
        }

        private void LoginWindow_Unloaded(object sender, RoutedEventArgs e)
        {
            DbRetryService.OnConnectionStatusChanged -= DbRetryService_OnConnectionStatusChanged;
        }

        private void DbRetryService_OnConnectionStatusChanged(bool isAvailable)
        {
            Dispatcher.Invoke(() =>
            {
                if (isAvailable)
                {
                    PnlDbWarning.Visibility = Visibility.Collapsed;
                    if (LblError.Text.Contains("No se ha iniciado la base de datos"))
                    {
                        LblError.Visibility = Visibility.Collapsed;
                    }
                }
                else
                {
                    PnlDbWarning.Visibility = Visibility.Visible;
                    ShowError("No se ha iniciado la base de datos (reintentando cada 10s)...");
                }
            });
        }

        private async System.Threading.Tasks.Task<bool> CheckDatabaseStatusAsync()
        {
            bool isAvailable = await DbRetryService.CheckConnectionOrStartRetryAsync();
            if (!isAvailable)
            {
                PnlDbWarning.Visibility = Visibility.Visible;
                ShowError("No se ha iniciado la base de datos (reintentando cada 10s)...");
            }
            else
            {
                PnlDbWarning.Visibility = Visibility.Collapsed;
                if (LblError.Text.Contains("No se ha iniciado la base de datos"))
                {
                    LblError.Visibility = Visibility.Collapsed;
                }
            }
            return isAvailable;
        }

        private async void BtnRetryDb_Click(object sender, RoutedEventArgs e)
        {
            BtnRetryDb.IsEnabled = false;
            bool isAvailable = await CheckDatabaseStatusAsync();
            BtnRetryDb.IsEnabled = true;
            if (isAvailable)
            {
                MessageBox.Show("¡Conexión exitosa con la base de datos!", "Base de Datos Conectada", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string username = TxtUsername.Text;
            string password = TxtPassword.Password;

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                ShowError("Ingrese usuario y contraseña");
                return;
            }

            BtnLogin.IsEnabled = false;

            // Validar si la base de datos está disponible antes de intentar login
            bool isDbUp = await DbRetryService.CheckConnectionOrStartRetryAsync();
            if (!isDbUp)
            {
                PnlDbWarning.Visibility = Visibility.Visible;
                ShowError("No se ha iniciado la base de datos (reintentando cada 10s)...");
                BtnLogin.IsEnabled = true;
                return;
            }
            else
            {
                PnlDbWarning.Visibility = Visibility.Collapsed;
            }

            bool success = await _authService.Login(username, password);
            BtnLogin.IsEnabled = true;

            if (success)
            {
                MainWindow mainWindow = new MainWindow();
                mainWindow.Show();
                this.Close();
            }
            else
            {
                ShowError("Usuario o contraseña incorrectos");
            }
        }

        private void ShowError(string message)
        {
            LblError.Text = message;
            LblError.Visibility = Visibility.Visible;
        }

        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}

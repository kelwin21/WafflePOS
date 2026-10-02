using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows;
using ArcangelPos.Services;
using ArcangelPos.Models;

namespace ArcangelPos.UI
{
    public partial class SettingsView : UserControl
    {
        private readonly CommissionService _commissionService = new CommissionService();
        private CommissionSetting _currentCommissionSetting;

        public SettingsView()
        {
            InitializeComponent();
            LoadSettings();
        }

        private async void LoadSettings()
        {
            // Restricción de visibilidad solo para la clave administrativa maestra
            bool isAdminMaster = AuthService.CurrentUser?.UserName?.ToLower() == "admin";
            AdminSecuritySection.Visibility = isAdminMaster ? Visibility.Visible : Visibility.Collapsed;

            TxtCurrentVersion.Text = $"Versión Instalada: {UpdateService.GetCurrentVersion()}";
            PrinterNameBox.Text = ConfigService.Current.PrinterName;
            DbIpBox.Text = ConfigService.Current.DbIp;
            TxtBusinessName.Text = ConfigService.Current.BusinessName;
            TxtAdminPass.Password = ConfigService.Current.AdminPassword;
            TxtVoucherPass.Password = ConfigService.Current.VoucherPassword;
            TogAllowNegativeStock.IsChecked = ConfigService.Current.AllowNegativeStock;
            TogAutoStartWithWindows.IsChecked = AutoStartService.IsAutoStartEnabled();

            // Set CierreLimitCombo
            foreach (ComboBoxItem item in CierreLimitCombo.Items)
            {
                if (item.Tag.ToString() == ConfigService.Current.CierrePrintLimit.ToString())
                {
                    CierreLimitCombo.SelectedItem = item;
                    break;
                }
            }
            
            if (ConfigService.Current.PrinterWidth == 80)
                PrinterWidthBox.SelectedIndex = 1;
            else
                PrinterWidthBox.SelectedIndex = 0;

            _currentCommissionSetting = await _commissionService.GetSettingsAsync();
            if (_currentCommissionSetting != null)
            {
                CboTipoComision.SelectedIndex = _currentCommissionSetting.Tipo == "POR_PRODUCTO" ? 1 : 0;
                TxtMinimoCantidad.Text = _currentCommissionSetting.MinimoCantidad.ToString();
                TxtMinimoValor.Text = _currentCommissionSetting.MinimoValor.ToString();
                TxtValorComision.Text = _currentCommissionSetting.ValorComision.ToString();
                TogEsPorcentaje.IsChecked = _currentCommissionSetting.EsPorcentaje;
            }

            // Email settings
            TogEmailEnabled.IsChecked = ConfigService.Current.EmailEnabled;
            TxtEmailTo.Text = ConfigService.Current.EmailTo;
            TxtEmailFrom.Text = ConfigService.Current.EmailFrom;
            TxtEmailPassword.Password = SecureStore.Unprotect(ConfigService.Current.EmailPassword);
            TxtSmtpHost.Text = ConfigService.Current.SmtpHost;
            TxtSmtpPort.Text = ConfigService.Current.SmtpPort.ToString();
            TogEmailOnSale.IsChecked = ConfigService.Current.EmailOnSale;
            TogEmailOnApartado.IsChecked = ConfigService.Current.EmailOnApartado;
            TogEmailOnVale.IsChecked = ConfigService.Current.EmailOnVale;
            TogEmailOnReturn.IsChecked = ConfigService.Current.EmailOnReturn;
            EmailConfigPanel.Visibility = ConfigService.Current.EmailEnabled ? Visibility.Visible : Visibility.Collapsed;

            // Backup settings
            TogBackupEnabled.IsChecked = ConfigService.Current.BackupEnabled;
            foreach (ComboBoxItem b in CboBackupFrequency.Items)
            {
                if (b.Tag.ToString() == ConfigService.Current.BackupFrequency)
                {
                    CboBackupFrequency.SelectedItem = b;
                    break;
                }
            }
            TxtBackupDays.Text = ConfigService.Current.BackupDaysInterval.ToString();
            TxtBackupTime.Text = ConfigService.Current.BackupTime;
            UpdateBackupUi();
            UpdateLastBackupLabel();
        }

        private void UpdateBackupUi()
        {
            bool enabled = TogBackupEnabled.IsChecked == true;
            BackupConfigPanel.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

            bool isNdays = CboBackupFrequency.SelectedItem is ComboBoxItem bi &&
                           bi.Tag.ToString() == "ndays";
            BackupDaysPanel.Visibility = (enabled && isNdays) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateLastBackupLabel()
        {
            var last = ConfigService.Current.LastBackupDate;
            string folder = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backup");
            LblLastBackup.Text = last.HasValue
                ? $"Último respaldo: {last.Value:dd/MM/yyyy HH:mm} — Carpeta: {folder}"
                : $"Aún no se ha realizado ningún respaldo — Carpeta: {folder}";
        }

        private void TogBackupEnabled_Changed(object sender, RoutedEventArgs e)
        {
            UpdateBackupUi();
        }

        private void CboBackupFrequency_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            UpdateBackupUi();
        }

        private async void BtnBackupNow_Click(object sender, RoutedEventArgs e)
        {
            BtnBackupNow.IsEnabled = false;
            BtnBackupNow.Content = "⏳ Respaldando...";
            LblBackupResult.Text = "";
            try
            {
                string file = await BackupService.RunBackupAsync();
                LblBackupResult.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Green);
                LblBackupResult.Text = $"✅ Respaldo completado: {file}";
                UpdateLastBackupLabel();
            }
            catch (System.Exception ex)
            {
                LblBackupResult.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Red);
                LblBackupResult.Text = $"❌ Error al respaldar: {ex.Message}";
            }
            finally
            {
                BtnBackupNow.IsEnabled = true;
                BtnBackupNow.Content = "💾 HACER RESPALDO AHORA";
            }
        }

        private void TogEmailEnabled_Changed(object sender, RoutedEventArgs e)
        {
            bool enabled = TogEmailEnabled.IsChecked == true;
            EmailConfigPanel.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void BtnTestEmail_Click(object sender, RoutedEventArgs e)
        {
            // Temporarily apply current UI values for the test
            ConfigService.Current.EmailEnabled = true;
            ConfigService.Current.EmailTo = TxtEmailTo.Text;
            ConfigService.Current.EmailFrom = TxtEmailFrom.Text;
            ConfigService.Current.EmailPassword = TxtEmailPassword.Password;
            ConfigService.Current.SmtpHost = TxtSmtpHost.Text;
            if (int.TryParse(TxtSmtpPort.Text, out int port))
                ConfigService.Current.SmtpPort = port;

            if (string.IsNullOrWhiteSpace(ConfigService.Current.EmailTo) ||
                string.IsNullOrWhiteSpace(ConfigService.Current.EmailFrom) ||
                string.IsNullOrWhiteSpace(ConfigService.Current.EmailPassword) ||
                string.IsNullOrWhiteSpace(ConfigService.Current.SmtpHost))
            {
                MessageBox.Show("Complete todos los campos de email antes de probar.", "Datos incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BtnTestEmail.IsEnabled = false;
            BtnTestEmail.Content = "⏳ Enviando...";
            try
            {
                await EmailService.SendTestEmailAsync();
                MessageBox.Show($"✅ Email de prueba enviado correctamente a {ConfigService.Current.EmailTo}.",
                    "Email Enviado", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"❌ Error al enviar el email:\n\n{ex.Message}\n\nVerifica las credenciales y el servidor SMTP.",
                    "Error de Email", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnTestEmail.IsEnabled = true;
                BtnTestEmail.Content = "📧 PROBAR EMAIL";
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            ConfigService.Current.PrinterName = PrinterNameBox.Text;
            ConfigService.Current.DbIp = DbIpBox.Text;
            ConfigService.Current.BusinessName = TxtBusinessName.Text;
            
            // La clave administrativa solo la guarda el maestro
            if (AuthService.CurrentUser?.UserName?.ToLower() == "admin")
            {
                ConfigService.Current.AdminPassword = TxtAdminPass.Password;
            }

            // La clave de vales la pueden guardar todos los administradores (si están en esta vista)
            ConfigService.Current.VoucherPassword = TxtVoucherPass.Password;

            if (PrinterWidthBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out int width))
            {
                ConfigService.Current.PrinterWidth = width;
            }

            // Email settings
            ConfigService.Current.EmailEnabled = TogEmailEnabled.IsChecked == true;
            ConfigService.Current.EmailTo = TxtEmailTo.Text.Trim();
            ConfigService.Current.EmailFrom = TxtEmailFrom.Text.Trim();
            ConfigService.Current.EmailPassword = SecureStore.Protect(TxtEmailPassword.Password);
            ConfigService.Current.SmtpHost = TxtSmtpHost.Text.Trim();
            if (int.TryParse(TxtSmtpPort.Text, out int smtpPort))
                ConfigService.Current.SmtpPort = smtpPort;

            ConfigService.Current.EmailOnSale = TogEmailOnSale.IsChecked == true;
            ConfigService.Current.EmailOnApartado = TogEmailOnApartado.IsChecked == true;
            ConfigService.Current.EmailOnVale = TogEmailOnVale.IsChecked == true;
            ConfigService.Current.EmailOnReturn = TogEmailOnReturn.IsChecked == true;

            // Backup settings
            ConfigService.Current.BackupEnabled = TogBackupEnabled.IsChecked == true;
            if (CboBackupFrequency.SelectedItem is ComboBoxItem fb)
                ConfigService.Current.BackupFrequency = fb.Tag.ToString();
            int.TryParse(TxtBackupDays.Text, out int backupDays);
            if (backupDays < 1) backupDays = 1;
            ConfigService.Current.BackupDaysInterval = backupDays;
            ConfigService.Current.BackupTime = string.IsNullOrWhiteSpace(TxtBackupTime.Text) ? "03:00" : TxtBackupTime.Text.Trim();

            ConfigService.Save();

            // Aplicar / actualizar la tarea programada de respaldo
            if (ConfigService.Current.BackupEnabled)
                BackupScheduler.RegisterTask(ConfigService.Current.BackupFrequency, ConfigService.Current.BackupDaysInterval, ConfigService.Current.BackupTime);
            else
                BackupScheduler.DeleteTask();

            if (_currentCommissionSetting != null)
            {
                _currentCommissionSetting.Tipo = CboTipoComision.SelectedIndex == 1 ? "POR_PRODUCTO" : "POR_VENTA";
                int.TryParse(TxtMinimoCantidad.Text, out int minQty);
                decimal.TryParse(TxtMinimoValor.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal minVal);
                decimal.TryParse(TxtValorComision.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal valCom);
                
                _currentCommissionSetting.MinimoCantidad = minQty;
                _currentCommissionSetting.MinimoValor = minVal;
                _currentCommissionSetting.ValorComision = valCom;
                _currentCommissionSetting.EsPorcentaje = TogEsPorcentaje.IsChecked ?? false;

                await _commissionService.SaveSettingsAsync(_currentCommissionSetting);
            }
            if (CierreLimitCombo.SelectedItem is ComboBoxItem limitItem)
            {
                ConfigService.Current.CierrePrintLimit = int.Parse(limitItem.Tag.ToString());
            }

            ConfigService.Current.AllowNegativeStock = TogAllowNegativeStock.IsChecked ?? false;

            bool autoStart = TogAutoStartWithWindows.IsChecked ?? false;
            AutoStartService.SetAutoStart(autoStart);
            ConfigService.Current.AutoStartWithWindows = autoStart;

            ConfigService.Save();
            MessageBox.Show("Configuración guardada correctamente.");
        }

        private void CierreLimitCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Optional: handled in Save_Click
        }

        private async void BtnCheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            await UpdateService.CheckForUpdatesAsync(silentIfNoUpdate: false);
        }
    }
}

using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using MySqlConnector;
using ArcangelPos.Services;
using ArcangelPos.Data;

namespace ArcangelPos.UI
{
    public partial class SetupWindow : Window
    {
        private string _selectedImagePath;
        private string _icoPath;

        // Hash bcrypt de la contraseña admin (Ymirkel.21)
        private const string AdminPasswordPlain = "Ymirkel.21";
        private const string AdminPasswordHash = "$2a$12$FzubyeApmZaj8hJSbAGFp.LzHb5nmP5S/VTleeZVfPMYKsy2AzmQ2";

        public SetupWindow()
        {
            InitializeComponent();
            Loaded += SetupWindow_Loaded;
        }

        private void SetupWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Precargar valores existentes si hay configuración previa
            var cfg = ConfigService.Current;
            if (!string.IsNullOrWhiteSpace(cfg.DbIp)) TxtDbIp.Text = cfg.DbIp;
            if (cfg.DbPort != 0) TxtDbPort.Text = cfg.DbPort.ToString();
            if (!string.IsNullOrWhiteSpace(cfg.DbName)) TxtDbName.Text = cfg.DbName;
            if (!string.IsNullOrWhiteSpace(cfg.DbUser)) TxtDbUser.Text = cfg.DbUser;
            if (!string.IsNullOrWhiteSpace(cfg.BusinessName)) TxtBusinessName.Text = cfg.BusinessName;
            if (!string.IsNullOrWhiteSpace(cfg.DbPassword)) TxtDbPassword.Password = SecureStore.Unprotect(cfg.DbPassword);
            if (!string.IsNullOrWhiteSpace(cfg.StoreIcon) && File.Exists(cfg.StoreIcon))
            {
                _icoPath = cfg.StoreIcon;
                LblImagePath.Text = cfg.StoreIcon;
                ImgPreview.Source = LoadImage(cfg.StoreIcon);
            }
        }

        private void BtnSelectImage_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Seleccionar imagen de la tienda",
                Filter = "Imágenes (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp|Todos los archivos (*.*)|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                _selectedImagePath = dlg.FileName;
                LblImagePath.Text = _selectedImagePath;
                ImgPreview.Source = LoadImage(_selectedImagePath);
            }
        }

        private async void BtnTestDb_Click(object sender, RoutedEventArgs e)
        {
            if (!TryParseDb(out string server, out int port, out string user, out string pass, out string db))
                return;

            BtnTestDb.IsEnabled = false;
            LblDbStatus.Text = "Probando conexión...";
            LblDbStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Gray);

            string conn = $"Server={server};Port={port};Uid={user};Pwd={pass};SslMode=None;ConnectionTimeout=5;";
            try
            {
                using var c = new MySqlConnection(conn);
                await c.OpenAsync();
                LblDbStatus.Text = $"✅ Conexión exitosa. Servidor MySQL {c.ServerVersion}.";
                LblDbStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Green);
            }
            catch (Exception ex)
            {
                LblDbStatus.Text = $"❌ Error de conexión: {ex.Message}";
                LblDbStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Red);
            }
            finally
            {
                BtnTestDb.IsEnabled = true;
            }
        }

        private async void BtnFinish_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtBusinessName.Text))
            {
                MessageBox.Show("Ingrese el nombre de la tienda.", "Dato requerido", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!TryParseDb(out string server, out int port, out string user, out string pass, out string db))
                return;

            BtnFinish.IsEnabled = false;
            BtnFinish.Content = "⏳ Configurando...";
            LblStatus.Text = "Configurando base de datos y guardando configuración...";

            try
            {
                // 1. Crear BD y esquema
                await ConfigureDatabaseAsync(server, port, user, pass, db);
                LblStatus.Text += "\n✓ Base de datos configurada.";

                // 2. Generar icono .ico a partir de la imagen seleccionada
                string ico = GenerateIcon();
                if (ico != null) LblStatus.Text += "\n✓ Icono generado.";

                // 3. Guardar configuración
                SaveConfig(server, port, user, pass, db, ico);
                LblStatus.Text += "\n✓ Configuración guardada.";

                LblStatus.Text += "\n\n✔ Sistema configurado correctamente. Se abrirá el inicio de sesión.";
                LblStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Green);

                // 4. Abrir ventana de login
                var login = new LoginWindow();
                login.Show();
                this.Close();
            }
            catch (Exception ex)
            {
                LblStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Red);
                LblStatus.Text = $"❌ Error: {ex.Message}";
                BtnFinish.IsEnabled = true;
                BtnFinish.Content = "✔ GUARDAR Y CONFIGURAR SISTEMA";
            }
        }

        private bool TryParseDb(out string server, out int port, out string user, out string pass, out string db)
        {
            server = TxtDbIp.Text.Trim();
            user = TxtDbUser.Text.Trim();
            pass = TxtDbPassword.Password;
            db = TxtDbName.Text.Trim();

            if (string.IsNullOrWhiteSpace(server) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(db))
            {
                MessageBox.Show("Complete el servidor, usuario y nombre de la base de datos.", "Datos incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
                port = 0;
                return false;
            }
            if (!int.TryParse(TxtDbPort.Text.Trim(), out port) || port <= 0)
            {
                MessageBox.Show("Ingrese un puerto válido.", "Puerto inválido", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            return true;
        }

        private async System.Threading.Tasks.Task ConfigureDatabaseAsync(string server, int port, string user, string pass, string db)
        {
            string serverConn = $"Server={server};Port={port};Uid={user};Pwd={pass};SslMode=None;AllowUserVariables=True;";

            // 1. Crear la base de datos si no existe
            using (var c = new MySqlConnection(serverConn))
            {
                await c.OpenAsync();
                using var cmd = new MySqlCommand($"CREATE DATABASE IF NOT EXISTS `{db}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;", c);
                await cmd.ExecuteNonQueryAsync();
            }

            // 2. Ejecutar el esquema (migrate_db.sql) sobre la base de datos creada
            string schemaPath = FindSchemaFile();
            if (string.IsNullOrWhiteSpace(schemaPath))
                throw new Exception("No se encontró el archivo de esquema (migrate_db.sql). Revise la instalación.");

            string schemaSql = File.ReadAllText(schemaPath, System.Text.Encoding.UTF8);
            schemaSql = schemaSql.Replace("`arcangelv2`", $"`{db}`");

            string dbConn = $"{serverConn}Database={db};";
            using (var c = new MySqlConnection(dbConn))
            {
                await c.OpenAsync();
                await SqlScriptRunner.ExecuteAsync(c, schemaSql);

                // 3. Asegurar la contraseña del usuario admin = Ymirkel.21
                string updateAdmin = "UPDATE users SET password = @hash WHERE user_name = 'admin'";
                using var cmd = new MySqlCommand(updateAdmin, c);
                cmd.Parameters.AddWithValue("@hash", AdminPasswordHash);
                await cmd.ExecuteNonQueryAsync();

                // 4. Guardar / actualizar los datos de la tienda (store id 1)
                string upsertStore = @"
                    INSERT INTO stores (id, nombre, nit, direccion, telefonos, created_at, updated_at)
                    VALUES (1, @nombre, @nit, @direccion, @telefonos, NOW(), NOW())
                    ON DUPLICATE KEY UPDATE
                        nombre = @nombre, nit = @nit, direccion = @direccion, telefonos = @telefonos, updated_at = NOW();";
                using var storeCmd = new MySqlCommand(upsertStore, c);
                storeCmd.Parameters.AddWithValue("@nombre", TxtBusinessName.Text.Trim());
                storeCmd.Parameters.AddWithValue("@nit", TxtNit.Text.Trim());
                storeCmd.Parameters.AddWithValue("@direccion", TxtAddress.Text.Trim());
                storeCmd.Parameters.AddWithValue("@telefonos", TxtPhones.Text.Trim());
                await storeCmd.ExecuteNonQueryAsync();
            }
        }

        private string FindSchemaFile()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = {
                Path.Combine(baseDir, "Data", "migrate_db.sql"),
                Path.Combine(baseDir, "migrate_db.sql"),
                Path.Combine(baseDir, "Data", "setup_db.sql"),
                Path.Combine(@"C:\www\ArcangelPos\Data", "migrate_db.sql"),
                Path.Combine(@"C:\www\ArcangelPos\Data", "setup_db.sql")
            };
            foreach (var p in candidates)
            {
                if (File.Exists(p)) return p;
            }
            return null;
        }

        private string GenerateIcon()
        {
            string source = _selectedImagePath;
            if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
            {
                // Reutilizar el icono ya existente si no se seleccionó uno nuevo
                if (!string.IsNullOrWhiteSpace(_icoPath) && File.Exists(_icoPath)) return _icoPath;
                return null;
            }

            string ico = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "StoreIcon.ico");
            try
            {
                using var img = Image.FromFile(source);
                using var bmp = new Bitmap(img, new System.Drawing.Size(256, 256));
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                byte[] png = ms.ToArray();

                using var fs = File.Create(ico);
                using var bw = new BinaryWriter(fs);
                bw.Write((ushort)0);      // reserved
                bw.Write((ushort)1);      // type: icon
                bw.Write((ushort)1);      // count
                bw.Write((byte)0);        // width (0 = 256)
                bw.Write((byte)0);        // height (0 = 256)
                bw.Write((byte)0);        // color count
                bw.Write((byte)0);        // reserved
                bw.Write((ushort)1);      // planes
                bw.Write((ushort)32);     // bit count
                bw.Write((uint)png.Length); // bytes in resource
                bw.Write((uint)22);       // image offset
                bw.Write(png);

                _icoPath = ico;
                return ico;
            }
            catch (Exception ex)
            {
                LoggerService.LogError("[Setup] Error generando icono", ex);
                return null;
            }
        }

        private void SaveConfig(string server, int port, string user, string pass, string db, string ico)
        {
            var cfg = ConfigService.Current;
            cfg.DbIp = server;
            cfg.DbPort = port;
            cfg.DbUser = user;
            cfg.DbName = db;
            cfg.DbPassword = SecureStore.Protect(pass);
            cfg.BusinessName = TxtBusinessName.Text.Trim();
            cfg.SetupCompleted = true;
            if (!string.IsNullOrWhiteSpace(ico)) cfg.StoreIcon = ico;
            cfg.AdminPassword = AdminPasswordPlain;
            cfg.VoucherPassword = string.IsNullOrWhiteSpace(cfg.VoucherPassword) ? "1234" : cfg.VoucherPassword;
            ConfigService.Save();

            // Aplicar el icono al window actual y a futuras ventanas vía MainWindow
            if (!string.IsNullOrWhiteSpace(ico) && File.Exists(ico))
            {
                this.Icon = LoadImage(ico);
            }
        }

        private static BitmapImage LoadImage(string path)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(path, UriKind.Absolute);
                bi.EndInit();
                return bi;
            }
            catch
            {
                return null;
            }
        }
    }
}
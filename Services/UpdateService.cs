using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace ArcangelPos.Services
{
    public class UpdateInfo
    {
        public string Version { get; set; } = string.Empty;
        public string ReleaseNotes { get; set; } = string.Empty;
        public string DownloadUrl { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
    }

    public static class UpdateService
    {
        private const string GITHUB_RELEASES_URL = "https://api.github.com/repos/kelwin21/ArcangelPos/releases/latest";

        public static Version GetCurrentVersion()
        {
            var assembly = Assembly.GetExecutingAssembly();
            var infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

            if (!string.IsNullOrEmpty(infoVersion) && Version.TryParse(infoVersion.Split('+')[0], out var parsedInfoVer))
            {
                return parsedInfoVer;
            }

            return assembly.GetName().Version ?? new Version(1, 0, 0, 0);
        }

        public static async Task CheckForUpdatesAsync(bool silentIfNoUpdate = true)
        {
            try
            {
                var updateInfo = await FetchLatestReleaseAsync();
                if (updateInfo == null)
                {
                    if (!silentIfNoUpdate)
                    {
                        MessageBox.Show("No se pudo obtener información sobre actualizaciones desde GitHub o no se encontró un ejecutable publicado en el Release.", "Actualización", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    return;
                }

                var currentVersion = GetCurrentVersion();
                if (Version.TryParse(updateInfo.Version, out var latestVersion))
                {
                    if (latestVersion > currentVersion)
                    {
                        var result = MessageBox.Show(
                            $"Existe una nueva versión disponible ({updateInfo.Version}).\nTu versión actual es ({currentVersion}).\n\nNotas de la versión:\n{updateInfo.ReleaseNotes}\n\n¿Deseas descargar e instalar la actualización ahora?",
                            "Actualización Disponible",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question);

                        if (result == MessageBoxResult.Yes)
                        {
                            await DownloadAndExecuteUpdateAsync(updateInfo);
                        }
                    }
                    else if (!silentIfNoUpdate)
                    {
                        MessageBox.Show($"Estás utilizando la versión más reciente ({currentVersion}).", "Sistema Actualizado", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al verificar actualización", ex);
                if (!silentIfNoUpdate)
                {
                    MessageBox.Show($"Error al verificar actualizaciones: {ex.Message}", "Error de Actualización", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private static async Task<UpdateInfo?> FetchLatestReleaseAsync()
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("User-Agent", "ArcangelPos-AutoUpdater");

            var response = await client.GetAsync(GITHUB_RELEASES_URL);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string tagName = root.GetProperty("tag_name").GetString() ?? "";
            string cleanVersion = tagName.TrimStart('v', 'V');
            string body = root.TryGetProperty("body", out var bodyEl) ? (bodyEl.GetString() ?? "") : "";

            string downloadUrl = string.Empty;
            string fileName = string.Empty;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string name = asset.GetProperty("name").GetString() ?? "";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
                        fileName = name;
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(downloadUrl))
            {
                return null;
            }

            return new UpdateInfo
            {
                Version = cleanVersion,
                ReleaseNotes = body,
                DownloadUrl = downloadUrl,
                FileName = fileName
            };
        }

        private static async Task DownloadAndExecuteUpdateAsync(UpdateInfo updateInfo)
        {
            string tempPath = Path.Combine(Path.GetTempPath(), updateInfo.FileName);

            try
            {
                using var client = new HttpClient();
                var bytes = await client.GetByteArrayAsync(updateInfo.DownloadUrl);
                await File.WriteAllBytesAsync(tempPath, bytes);

                MessageBox.Show("La actualización se ha descargado correctamente. La aplicación se cerrará para ejecutar el instalador.", "Actualizando Arcangel POS", MessageBoxButton.OK, MessageBoxImage.Information);

                Process.Start(new ProcessStartInfo
                {
                    FileName = tempPath,
                    UseShellExecute = true
                });

                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al descargar/ejecutar el instalador de actualización", ex);
                MessageBox.Show($"No se pudo completar la descarga de la actualización: {ex.Message}", "Error de Actualización", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

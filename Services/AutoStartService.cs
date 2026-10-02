using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace ArcangelPos.Services
{
    public static class AutoStartService
    {
        private const string AppName = "ArcangelPOS";
        private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
                return key?.GetValue(AppName) != null;
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAutoStart(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
                if (key == null) return false;

                if (enable)
                {
                    string? exePath = Process.GetCurrentProcess().MainModule?.FileName;
                    if (string.IsNullOrEmpty(exePath))
                    {
                        exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                    }

                    key.SetValue(AppName, $"\"{exePath}\"");
                    LoggerService.LogInfo("[AutoStart] Inicio automático con Windows ACTIVADO.");
                }
                else
                {
                    key.DeleteValue(AppName, false);
                    LoggerService.LogInfo("[AutoStart] Inicio automático con Windows DESACTIVADO.");
                }
                return true;
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al modificar el Registro de Windows para inicio automático", ex);
                return false;
            }
        }
    }
}

using System;
using System.Security.Cryptography;
using System.Text;

namespace ArcangelPos.Services
{
    /// <summary>
    /// Protege secretos (contraseñas) en app_settings.json usando DPAPI
    /// (Windows Data Protection API, ámbito del usuario actual).
    /// Los valores cifrados se guardan con prefijo "enc:". Los que no llevan el prefijo
    /// se consideran texto plano (por compatibilidad) y se devuelven tal cual.
    /// </summary>
    public static class SecureStore
    {
        private const string Prefix = "enc:";

        public static bool IsEncrypted(string value)
        {
            return !string.IsNullOrEmpty(value) && value.StartsWith(Prefix);
        }

        /// <summary>Cifra un texto plano. Devuelve cadena vacía si la entrada está vacía.</summary>
        public static string Protect(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return plainText;
            byte[] data = Encoding.UTF8.GetBytes(plainText);
            byte[] encrypted = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
            return Prefix + Convert.ToBase64String(encrypted);
        }

        /// <summary>Descifra un valor. Si no está cifrado (sin prefijo "enc:"), lo devuelve tal cual.</summary>
        public static string Unprotect(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            if (!value.StartsWith(Prefix)) return value; // texto plano
            try
            {
                byte[] encrypted = Convert.FromBase64String(value.Substring(Prefix.Length));
                byte[] data = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(data);
            }
            catch
            {
                // No se pudo desencriptar (p. ej. archivo copiado a otra máquina/usuario).
                return value;
            }
        }
    }
}
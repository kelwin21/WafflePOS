using System;
using System.IO;
using System.Linq;

namespace ArcangelPos.Services
{
    public static class LoggerService
    {
        private static readonly string LogsDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");

        static LoggerService()
        {
            if (!Directory.Exists(LogsDirectory))
            {
                Directory.CreateDirectory(LogsDirectory);
            }
            CleanupOldLogs();
        }

        public static void LogInfo(string message)
        {
            WriteToFile("INFO", message);
        }

        public static void LogWarning(string message)
        {
            WriteToFile("WARNING", message);
        }

        public static void LogError(string message, Exception ex = null)
        {
            string fullMessage = message;
            if (ex != null)
            {
                fullMessage += $"\nException: {ex.Message}\nStackTrace: {ex.StackTrace}";
            }
            WriteToFile("ERROR", fullMessage);
        }

        private static void WriteToFile(string level, string message)
        {
            try
            {
                string fileName = $"log_{DateTime.Now:yyyy-MM-dd}.txt";
                string filePath = Path.Combine(LogsDirectory, fileName);
                string logEntry = $"[{DateTime.Now:HH:mm:ss}] [{level}] {message}\n" + (new string('-', 50)) + "\n";
                
                File.AppendAllText(filePath, logEntry);
            }
            catch { }
        }

        public static void CleanupOldLogs()
        {
            try
            {
                var files = Directory.GetFiles(LogsDirectory, "log_*.txt")
                                     .Select(f => new FileInfo(f))
                                     .Where(f => f.LastWriteTime < DateTime.Now.AddDays(-5));

                foreach (var file in files)
                {
                    file.Delete();
                }
            }
            catch { }
        }
    }
}

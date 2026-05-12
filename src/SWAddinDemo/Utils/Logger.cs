using System;
using System.IO;

namespace SWAddinDemo.Utils
{
    public static class Logger
    {
        private static readonly string LogDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "SWAddinDemo");

        private static readonly string LogFilePath = Path.Combine(LogDirectory, "log.txt");
        private static readonly object LockObj = new object();
        private static bool _directoryCreated;

        public static void Log(string message)
        {
            try
            {
                lock (LockObj)
                {
                    if (!_directoryCreated)
                    {
                        Directory.CreateDirectory(LogDirectory);
                        _directoryCreated = true;
                    }
                    string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}";
                    File.AppendAllText(LogFilePath, line);
                }
            }
            catch
            {
                // Silently fail - logging should never crash the add-in
            }
        }

        public static void LogError(string message, Exception ex = null)
        {
            string logMessage = $"[ERROR] {message}";
            if (ex != null)
            {
                logMessage += $"{Environment.NewLine}  Exception: {ex.GetType().Name}: {ex.Message}";
                if (ex.StackTrace != null)
                {
                    logMessage += $"{Environment.NewLine}  StackTrace: {ex.StackTrace}";
                }
            }
            Log(logMessage);
        }

        public static void ClearLog()
        {
            try
            {
                if (File.Exists(LogFilePath))
                {
                    File.Delete(LogFilePath);
                }
            }
            catch
            {
                // Ignore
            }
        }
    }
}

using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using AccountCataloger.Core.Services;

namespace AccountCataloger.Client
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LogError("DispatcherUnhandledException", e.Exception);
            e.Handled = true;
            MessageBox.Show($"Unexpected UI error:\n{e.Exception.Message}\n\nDetails written to {EsoPathDiscovery.AppDataRoot}\\client_error.log",
                "Elder Almanac Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
                LogError("UnhandledException", ex);
        }

        private static void LogError(string source, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(EsoPathDiscovery.AppDataRoot);
                string logPath = Path.Combine(EsoPathDiscovery.AppDataRoot, "client_error.log");
                File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {source}: {ex}\r\n\r\n");
            }
            catch
            {
            }
        }
    }
}

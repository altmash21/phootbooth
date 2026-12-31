using System;
using System.IO;
using System.Windows;
using PhotoBoothPro.Views;

namespace PhotoBoothPro
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                LogCrash("AppDomain", args.ExceptionObject as Exception);
            };

            DispatcherUnhandledException += (s, args) =>
            {
                LogCrash("Dispatcher", args.Exception);
                MessageBox.Show("An unexpected error occurred:\n" + args.Exception.Message, "PhotoBooth Pro", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            };

            try
            {
                var opWindow = new OperatorWindow();
                opWindow.Show();
            }
            catch (Exception ex)
            {
                LogCrash("Startup", ex);
                MessageBox.Show("Fatal startup error:\n" + ex.Message, "PhotoBooth Pro", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }

        private static void LogCrash(string source, Exception ex)
        {
            try
            {
                string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
                File.AppendAllText(logPath, string.Format("[{0:yyyy-MM-dd HH:mm:ss}] [{1}] {2}\n{3}\n\n",
                    DateTime.Now, source, ex != null ? ex.Message : "Unknown exception", ex != null ? ex.StackTrace : ""));
            }
            catch { }
        }
    }
}

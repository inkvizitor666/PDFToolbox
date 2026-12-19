using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace PdfToolbox
{
    public partial class App : Application
    {
        public App()
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Report(e.Exception);
            e.Handled = true;
        }

        private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Report(e.ExceptionObject as Exception);
        }

        private void Report(Exception ex)
        {
            string msg = ex?.ToString() ?? "Неизвестная ошибка";
            try
            {
                string path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                    "PdfToolbox_error.log");
                File.AppendAllText(path, DateTime.Now + "\n" + msg + "\n\n");
            }
            catch { }
            MessageBox.Show(msg, "Ошибка PDF Toolbox", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // освобождаем файлы PDF, которые держит кэш
            PdfDocumentCache.Clear();
            base.OnExit(e);
        }
    }
}

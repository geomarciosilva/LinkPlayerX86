using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace LinkPlayer
{
    public partial class App : Application
    {
        private static Mutex mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            const string mutexName = "LinkPlayer_Unique_Mutex_2025";

            mutex = new Mutex(true, mutexName, out bool createdNew);

            if (!createdNew)
            {
                // Envia mensagem para a instância que já está rodando para restaurar a janela
                NamedPipeHelper.SendMessageToServer("restore");
                Shutdown();
                return;
            }

            NamedPipeHelper.StartPipeServer(OnPipeMessageReceived);

            var mainWindow = new MainWindow();
            Application.Current.MainWindow = mainWindow;
            mainWindow.Show();

            base.OnStartup(e);
        }

        private void OnPipeMessageReceived(string message)
        {
            if (message == "restore")
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (Application.Current.MainWindow is MainWindow mainWindow)
                    {
                        mainWindow.RestoreWindow();
                    }
                });
            }
        }
    }
}
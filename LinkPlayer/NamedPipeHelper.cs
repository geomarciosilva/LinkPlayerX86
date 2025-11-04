using System;
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;

namespace LinkPlayer
{
    public static class NamedPipeHelper
    {
        public const string PipeName = "LinkPlayerPipe";

        public static void StartPipeServer(Action<string> onMessageReceived)
        {
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    try
                    {
                        using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Message, PipeOptions.Asynchronous);
                        await server.WaitForConnectionAsync();

                        using var reader = new StreamReader(server);
                        var message = await reader.ReadLineAsync();

                        onMessageReceived?.Invoke(message);
                    }
                    catch (Exception)
                    {
                        // Ignorar erros
                    }
                }
            });
        }

        public static void SendMessageToServer(string message)
        {
            try
            {
                using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
                client.Connect(2000); // Timeout 2 segundos

                using var writer = new StreamWriter(client) { AutoFlush = true };
                writer.WriteLine(message);
            }
            catch
            {
                // Ignorar erro caso o servidor não esteja rodando
            }
        }
    }
}
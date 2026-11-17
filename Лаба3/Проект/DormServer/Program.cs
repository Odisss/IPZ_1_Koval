using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DormServer.Data;
using DormServer.Server;

namespace DormServer
{
    public static class Program
    {
        public const int DefaultPort = 5050;

        public static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            // Режим тестового клієнта: DormServer.exe client [host] [port]
            if (args.Length > 0 && args[0] == "client")
            {
                TestClient.DemoClient.Run(args.Length > 1 ? args[1] : "127.0.0.1",
                    args.Length > 2 ? int.Parse(args[2]) : DefaultPort);
                return;
            }

            Console.Title = "Сервер системи поселення в гуртожиток";
            int port = DefaultPort;
            if (args.Length > 0 && !int.TryParse(args[0], out port)) port = DefaultPort;

            try
            {
                var db = new Database();
                db.Initialize();
                TcpServer.Log(ConsoleColor.Green, "База даних: " + db.FilePath);
                db.PrintTable("Users", "rowid", 5);

                using (var cts = new CancellationTokenSource())
                {
                    Console.CancelKeyPress += (s, e) => { e.Cancel = true; cts.Cancel(); };
                    var server = new TcpServer(db, port);
                    var task = server.RunAsync(cts.Token);

                    // Під час запуску з Visual Studio автоматично відкриваємо тестовий клієнт у новому вікні
                    if (Debugger.IsAttached || (args.Length > 0 && args[0] == "--demo"))
                    {
                        await Task.Delay(1000);
                        Process.Start(new ProcessStartInfo(Environment.ProcessPath, "client 127.0.0.1 " + port)
                        {
                            UseShellExecute = true
                        });
                    }

                    await task;
                }
            }
            catch (Exception ex)
            {
                TcpServer.Log(ConsoleColor.Red, "Критична помилка сервера: " + ex.Message);
                Console.ReadLine();
            }
        }
    }
}

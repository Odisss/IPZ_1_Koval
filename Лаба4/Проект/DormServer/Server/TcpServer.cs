using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DormServer.Data;
using DormServer.Protocol;

namespace DormServer.Server
{
    /// <summary>
    /// Багатоклієнтський TCP-сервер: кожне підключення обробляється в окремій задачі.
    /// </summary>
    public class TcpServer
    {
        private readonly TcpListener _listener;
        private readonly Database _db;
        private static readonly object ConsoleLock = new object();
        private int _clientCounter;

        public int Port { get; }

        public TcpServer(Database db, int port)
        {
            _db = db;
            Port = port;
            _listener = new TcpListener(IPAddress.Any, port);
        }

        public async Task RunAsync(CancellationToken ct)
        {
            _listener.Start();
            Log(ConsoleColor.Green, "Сервер запущено. Очікування підключень на порту " + Port + "...");
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var client = await _listener.AcceptTcpClientAsync(ct);
                    var id = Interlocked.Increment(ref _clientCounter);
                    _ = Task.Run(() => HandleClientAsync(client, id, ct));
                }
            }
            catch (OperationCanceledException) { }
            finally { _listener.Stop(); }
        }

        private async Task HandleClientAsync(TcpClient client, int id, CancellationToken ct)
        {
            var endpoint = client.Client.RemoteEndPoint?.ToString() ?? "?";
            var name = "Клієнт #" + id + " (" + endpoint + ")";
            Log(ConsoleColor.Yellow, "Підключено: " + name);
            var handler = new RequestHandler(_db);
            try
            {
                using (client)
                using (var stream = client.GetStream())
                using (var reader = new StreamReader(stream, new UTF8Encoding(false)))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" })
                {
                    string line;
                    while ((line = await reader.ReadLineAsync(ct)) != null)
                    {
                        if (line.Length == 0) continue;
                        Response resp;
                        string cmd = "?";
                        try
                        {
                            var req = Json.Deserialize<Request>(line);
                            cmd = req?.Cmd ?? "?";
                            Log(ConsoleColor.Cyan, "<- " + name + " отримано пакет (" + Encoding.UTF8.GetByteCount(line) + " байт): " + Mask(line));
                            resp = handler.Handle(req);
                        }
                        catch (System.Text.Json.JsonException)
                        {
                            Log(ConsoleColor.Cyan, "<- " + name + " отримано пакет: " + line);
                            resp = Response.Fail("Некоректний формат пакета (очікується JSON)");
                        }
                        catch (Exception ex)
                        {
                            resp = Response.Fail("Внутрішня помилка сервера: " + ex.Message);
                        }

                        var json = Json.Serialize(resp);
                        await writer.WriteLineAsync(json);
                        Log(resp.Ok ? ConsoleColor.Green : ConsoleColor.Red,
                            "-> " + name + " відповідь " + cmd + ": " + Shorten(json, 300));

                        WriteLog(endpoint, cmd, resp.Ok ? "OK" : "ERROR: " + resp.Error);
                        if (handler.LastTouchedTable != null)
                            lock (ConsoleLock) _db.PrintTable(handler.LastTouchedTable);
                    }
                }
            }
            catch (IOException) { }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log(ConsoleColor.Red, "Помилка з'єднання " + name + ": " + ex.Message); }
            Log(ConsoleColor.Yellow, "Відключено: " + name);
        }

        private void WriteLog(string client, string cmd, string result)
        {
            try
            {
                using (var c = _db.Open())
                    Database.Exec(c, "INSERT INTO Logs (At, Client, Command, Result) VALUES ($a, $c, $m, $r)",
                        Database.P("$a", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")), Database.P("$c", client),
                        Database.P("$m", cmd), Database.P("$r", result));
            }
            catch (Exception ex) { Log(ConsoleColor.Red, "Не вдалося записати журнал: " + ex.Message); }
        }

        // Пароль у консолі не показуємо
        private static string Mask(string json)
        {
            return System.Text.RegularExpressions.Regex.Replace(json, "(\"password\"\\s*:\\s*\")[^\"]*\"", "$1***\"");
        }

        private static string Shorten(string s, int max) { return s.Length <= max ? s : s.Substring(0, max) + "..."; }

        public static void Log(ConsoleColor color, string text)
        {
            lock (ConsoleLock)
            {
                var old = Console.ForegroundColor;
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write("[" + DateTime.Now.ToString("HH:mm:ss") + "] ");
                Console.ForegroundColor = color;
                Console.WriteLine(text);
                Console.ForegroundColor = old;
            }
        }
    }
}

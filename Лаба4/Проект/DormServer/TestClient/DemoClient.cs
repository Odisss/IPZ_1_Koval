using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using DormServer.Protocol;

namespace DormServer.TestClient
{
    /// <summary>
    /// Тестовий клієнт: підключається до сервера і виконує сценарій перевірки API.
    /// Запуск: DormServer.exe client [host] [port]
    /// </summary>
    public static class DemoClient
    {
        private static StreamReader _reader;
        private static StreamWriter _writer;
        private static int _step;

        public static void Run(string host, int port)
        {
            Console.Title = "Тестовий TCP-клієнт";
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("Тестовий клієнт. Підключення до " + host + ":" + port + "...");
            try
            {
                using (var client = new TcpClient())
                {
                    client.Connect(host, port);
                    var stream = client.GetStream();
                    _reader = new StreamReader(stream, new UTF8Encoding(false));
                    _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                    Console.WriteLine("Підключено.\n");
                    Scenario();
                }
            }
            catch (SocketException ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Не вдалося підключитися до сервера: " + ex.Message);
                Console.ResetColor();
            }
            Console.WriteLine("\nСценарій завершено. Натисніть Enter для виходу.");
            Console.ReadLine();
        }

        private static void Scenario()
        {
            var suffix = DateTime.Now.ToString("HHmmss");

            Send("PING", null, null);
            Send("REGISTER", null, new JsonObject
            {
                ["login"] = "user" + suffix, ["password"] = "qwerty", ["fullName"] = "Шевченко Андрій",
                ["group"] = "КІ-301", ["email"] = "andrii" + suffix + "@lpnu.ua", ["gender"] = "Ч"
            });
            Send("LOGIN", null, new JsonObject { ["login"] = "user" + suffix, ["password"] = "wrong" });
            var login = Send("LOGIN", null, new JsonObject { ["login"] = "user" + suffix, ["password"] = "qwerty" });
            var token = login?["data"]?["token"]?.GetValue<string>();

            Send("GET_FREE_ROOMS", null, new JsonObject { ["dorm"] = "11" }); // без токена -> помилка
            var rooms = Send("GET_FREE_ROOMS", token, new JsonObject { ["dorm"] = "11" });
            var roomId = rooms?["data"]?[0]?["id"]?.GetValue<long>() ?? 1;

            var apply = Send("APPLY", token, new JsonObject { ["roomId"] = roomId, ["benefits"] = "Внутрішньо переміщена особа" });
            var requestId = apply?["data"]?["requestId"]?.GetValue<long>() ?? 0;
            Send("CONFIRM_PAYMENT", token, new JsonObject { ["requestId"] = requestId, ["receiptNumber"] = "KV-2026-" + suffix });

            var admin = Send("LOGIN", null, new JsonObject { ["login"] = "admin", ["password"] = "1234" });
            var adminToken = admin?["data"]?["token"]?.GetValue<string>();
            Send("APPROVE", adminToken, new JsonObject { ["requestId"] = requestId });

            Send("CONFIRM_PAYMENT", token, new JsonObject
            {
                ["requestId"] = requestId, ["receiptNumber"] = "KV-2026-" + suffix, ["months"] = 5
            });
            Send("GET_MY_REQUESTS", token, null);
            Send("UNKNOWN_CMD", token, null);
        }

        private static JsonNode Send(string cmd, string token, JsonObject data)
        {
            _step++;
            var req = new JsonObject { ["cmd"] = cmd, ["token"] = token, ["data"] = data };
            var line = req.ToJsonString(Json.Options);
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine(_step + ". -> " + line);
            _writer.WriteLine(line);
            var resp = _reader.ReadLine();
            var node = resp == null ? null : JsonNode.Parse(resp);
            var ok = node?["ok"]?.GetValue<bool>() == true;
            Console.ForegroundColor = ok ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine("   <- " + (resp != null && resp.Length > 260 ? resp.Substring(0, 260) + "..." : resp));
            Console.ResetColor();
            Thread.Sleep(700);
            return node;
        }
    }
}

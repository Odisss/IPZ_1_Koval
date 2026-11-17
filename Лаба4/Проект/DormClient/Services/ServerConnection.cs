using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace DormClient.Services
{
    /// <summary>Помилка, яку повернув сервер (ok = false).</summary>
    public class ServerException : InvalidOperationException
    {
        public ServerException(string message) : base(message) { }
    }

    /// <summary>Сервер недоступний або з'єднання розірвано.</summary>
    public class ConnectionException : Exception
    {
        public ConnectionException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// TCP-з'єднання з сервером. Протокол: один JSON-об'єкт на рядок.
    /// </summary>
    public class ServerConnection : IDisposable
    {
        private readonly object _lock = new object();
        private TcpClient _client;
        private StreamReader _reader;
        private StreamWriter _writer;

        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 5050;
        public string Token { get; set; }

        private void EnsureConnected()
        {
            if (_client != null && _client.Connected) return;
            Close();
            try
            {
                _client = new TcpClient { ReceiveTimeout = 5000, SendTimeout = 5000 };
                var connect = _client.BeginConnect(Host, Port, null, null);
                if (!connect.AsyncWaitHandle.WaitOne(3000))
                    throw new SocketException((int)SocketError.TimedOut);
                _client.EndConnect(connect);
                var stream = _client.GetStream();
                _reader = new StreamReader(stream, new UTF8Encoding(false));
                _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            }
            catch (Exception ex)
            {
                Close();
                throw new ConnectionException("Сервер недоступний (" + Host + ":" + Port + "). Перевірте, чи запущено DormServer.", ex);
            }
        }

        /// <summary>Надсилає команду і повертає поле data відповіді. Якщо ok = false — ServerException.</summary>
        public JsonNode Send(string cmd, JsonObject data = null)
        {
            lock (_lock)
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    EnsureConnected();
                    try
                    {
                        var req = new JsonObject { ["cmd"] = cmd, ["token"] = Token, ["data"] = data?.DeepClone() };
                        _writer.WriteLine(req.ToJsonString());
                        var line = _reader.ReadLine();
                        if (line == null) throw new IOException("Сервер закрив з'єднання");
                        var resp = JsonNode.Parse(line);
                        if (resp?["ok"]?.GetValue<bool>() != true)
                            throw new ServerException(resp?["error"]?.GetValue<string>() ?? "Невідома помилка сервера");
                        return resp["data"];
                    }
                    catch (IOException ex)
                    {
                        Close();
                        if (attempt == 1) throw new ConnectionException("З'єднання з сервером втрачено", ex);
                    }
                }
                throw new ConnectionException("З'єднання з сервером втрачено", null);
            }
        }

        public void Close()
        {
            try { _reader?.Dispose(); } catch { }
            try { _writer?.Dispose(); } catch { }
            try { _client?.Close(); } catch { }
            _reader = null; _writer = null; _client = null;
        }

        public void Dispose() { Close(); }
    }
}

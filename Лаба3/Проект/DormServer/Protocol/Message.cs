using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Encodings.Web;
using System.Text.Unicode;

namespace DormServer.Protocol
{
    /// <summary>
    /// Формат обміну: один JSON-об'єкт на рядок (UTF-8, завершується '\n').
    /// Запит:   {"cmd":"LOGIN","token":null,"data":{...}}
    /// Відповідь: {"ok":true,"error":null,"data":{...}}
    /// </summary>
    public class Request
    {
        public string Cmd { get; set; }
        public string Token { get; set; }
        public JsonObject Data { get; set; }

        public string GetString(string key)
        {
            if (Data == null || !Data.ContainsKey(key) || Data[key] == null) return null;
            var node = Data[key];
            string s;
            if (node is JsonValue jv && jv.TryGetValue<string>(out s)) return s;
            return node.ToJsonString();
        }

        public int GetInt(string key)
        {
            var s = GetString(key);
            int v;
            if (s == null || !int.TryParse(s.Trim('"'), out v))
                throw new ProtocolException("Поле '" + key + "' має бути цілим числом");
            return v;
        }
    }

    public class Response
    {
        public bool Ok { get; set; }
        public string Error { get; set; }
        public JsonNode Data { get; set; }

        public static Response Success(JsonNode data = null) { return new Response { Ok = true, Data = data }; }
        public static Response Fail(string error) { return new Response { Ok = false, Error = error }; }
    }

    public class ProtocolException : System.Exception
    {
        public ProtocolException(string message) : base(message) { }
    }

    public static class Json
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
        };

        public static string Serialize<T>(T obj) { return JsonSerializer.Serialize(obj, Options); }
        public static T Deserialize<T>(string s) { return JsonSerializer.Deserialize<T>(s, Options); }
    }
}

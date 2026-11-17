using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using DormClient.Models;

namespace DormClient.Services
{
    /// <summary>
    /// Джерело даних клієнта. Усі операції виконуються на сервері DormServer за протоколом TCP;
    /// локальні колекції лише відображають отримані з сервера дані.
    /// </summary>
    public class DataService
    {
        private static DataService _instance;
        public static DataService Instance { get { return _instance ?? (_instance = new DataService()); } }

        public ServerConnection Connection { get; } = new ServerConnection();

        public ObservableCollection<Room> Rooms { get; } = new ObservableCollection<Room>();
        public ObservableCollection<SettlementRequest> MyRequests { get; } = new ObservableCollection<SettlementRequest>();
        public ObservableCollection<SettlementRequest> AllRequests { get; } = new ObservableCollection<SettlementRequest>();

        public User CurrentUser { get; private set; }

        private DataService() { }

        // ---------- авторизація ----------
        public bool Login(string login, string password)
        {
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
                throw new ArgumentException("Введіть логін і пароль");
            try
            {
                var data = Connection.Send("LOGIN", new JsonObject { ["login"] = login.Trim(), ["password"] = password });
                Connection.Token = data["token"].GetValue<string>();
                CurrentUser = ParseUser(data["user"]);
                return true;
            }
            catch (ServerException ex) when (ex.Message.StartsWith("Невірний"))
            {
                return false;
            }
        }

        public void Logout()
        {
            Connection.Token = null;
            CurrentUser = null;
            Rooms.Clear(); MyRequests.Clear(); AllRequests.Clear();
        }

        public void Register(User user, string password)
        {
            if (string.IsNullOrWhiteSpace(user.FullName) || string.IsNullOrWhiteSpace(user.Login))
                throw new ArgumentException("Заповніть ПІБ та логін");
            if (string.IsNullOrEmpty(password) || password.Length < 4)
                throw new ArgumentException("Пароль має містити щонайменше 4 символи");
            if (string.IsNullOrWhiteSpace(user.Email) || !user.Email.Contains("@"))
                throw new FormatException("Некоректний email");
            var data = Connection.Send("REGISTER", new JsonObject
            {
                ["login"] = user.Login, ["password"] = password, ["fullName"] = user.FullName,
                ["group"] = user.Group, ["email"] = user.Email, ["gender"] = user.Gender
            });
            user.Id = data["userId"].GetValue<int>();
        }

        // ---------- завантаження даних ----------
        public void LoadRooms()
        {
            JsonNode data;
            try { data = Connection.Send("GET_FREE_ROOMS", new JsonObject { ["all"] = true }); }
            catch (ServerException ex) when (ex.Message.StartsWith("Місць не знайдено")) { data = new JsonArray(); }
            Rooms.Clear();
            foreach (var r in data.AsArray()) Rooms.Add(ParseRoom(r));
        }

        public void LoadMyRequests()
        {
            var data = Connection.Send("GET_MY_REQUESTS");
            MyRequests.Clear();
            foreach (var r in data.AsArray()) MyRequests.Add(ParseRequest(r));
        }

        public void LoadAllRequests()
        {
            var data = Connection.Send("GET_REQUESTS");
            AllRequests.Clear();
            foreach (var r in data.AsArray()) AllRequests.Add(ParseRequest(r));
        }

        public void RefreshAll()
        {
            LoadRooms();
            if (CurrentUser.Role == UserRole.Warden) LoadAllRequests();
            else LoadMyRequests();
        }

        // ---------- операції ----------
        public SettlementRequest Apply(Room room, string benefits)
        {
            if (room == null) throw new ArgumentNullException(nameof(room), "Оберіть кімнату");
            if (room.FreeBeds <= 0) throw new InvalidOperationException("У цій кімнаті немає вільних місць");
            var data = Connection.Send("APPLY", new JsonObject { ["roomId"] = room.Id, ["benefits"] = benefits });
            var id = data["requestId"].GetValue<int>();
            RefreshAll();
            foreach (var r in MyRequests) if (r.Id == id) return r;
            return new SettlementRequest { Id = id, Room = room };
        }

        public void Approve(SettlementRequest r)
        {
            Connection.Send("APPROVE", new JsonObject { ["requestId"] = r.Id });
            RefreshAll();
        }

        public void Reject(SettlementRequest r, string reason)
        {
            Connection.Send("REJECT", new JsonObject { ["requestId"] = r.Id, ["reason"] = reason });
            RefreshAll();
        }

        public string ConfirmPayment(SettlementRequest r, string receipt)
        {
            if (string.IsNullOrWhiteSpace(receipt) || receipt.Trim().Length < 6)
                throw new FormatException("Номер квитанції має містити щонайменше 6 символів");
            var data = Connection.Send("CONFIRM_PAYMENT", new JsonObject
            {
                ["requestId"] = r.Id, ["receiptNumber"] = receipt.Trim(), ["months"] = r.Months
            });
            var order = data["orderNumber"].GetValue<string>();
            RefreshAll();
            return order;
        }

        // ---------- перетворення JSON -> моделі ----------
        private static string Str(JsonNode n) { return n == null ? "" : n.GetValue<string>(); }

        private static User ParseUser(JsonNode n)
        {
            return new User
            {
                Id = n["id"].GetValue<int>(), Login = Str(n["login"]),
                FullName = Str(n["fullName"]), Group = Str(n["group"]), Email = Str(n["email"]),
                Gender = Str(n["gender"]),
                Role = Str(n["role"]) == "Warden" ? UserRole.Warden : UserRole.Student
            };
        }

        private static Room ParseRoom(JsonNode n)
        {
            return new Room
            {
                Id = n["id"].GetValue<int>(), DormNumber = n["dormNumber"].GetValue<int>(),
                Number = Str(n["number"]), Floor = n["floor"].GetValue<int>(),
                Capacity = n["capacity"].GetValue<int>(), FreeBeds = n["freeBeds"].GetValue<int>(),
                Gender = Str(n["gender"]), PricePerMonth = n["pricePerMonth"].GetValue<decimal>()
            };
        }

        private static SettlementRequest ParseRequest(JsonNode n)
        {
            var st = Str(n["status"]);
            var req = new SettlementRequest
            {
                Id = n["id"].GetValue<int>(),
                Student = new User
                {
                    Id = n["student"]["id"].GetValue<int>(), FullName = Str(n["student"]["fullName"]),
                    Group = Str(n["student"]["group"])
                },
                Room = ParseRoom(n["room"]),
                CreatedAt = DateTime.ParseExact(Str(n["createdAt"]), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Benefits = Str(n["benefits"]),
                RejectReason = Str(n["rejectReason"]),
                ReceiptNumber = Str(n["receiptNumber"]),
                Status = st == "Approved" ? RequestStatus.Approved
                       : st == "Rejected" ? RequestStatus.Rejected
                       : st == "Paid" ? RequestStatus.Paid : RequestStatus.Pending
            };
            req.Months = n["months"].GetValue<int>();
            return req;
        }
    }
}

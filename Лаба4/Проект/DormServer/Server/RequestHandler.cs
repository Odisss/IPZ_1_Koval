using System;
using System.Globalization;
using System.Text.Json.Nodes;
using DormServer.Data;
using DormServer.Protocol;
using Microsoft.Data.Sqlite;
using static DormServer.Data.Database;

namespace DormServer.Server
{
    /// <summary>
    /// Обробка команд API. Кожен метод відповідає одній команді протоколу.
    /// </summary>
    public class RequestHandler
    {
        private readonly Database _db;
        public string LastTouchedTable { get; private set; }

        public RequestHandler(Database db) { _db = db; }

        private class Session { public long UserId; public string Role; public string Gender; }

        public Response Handle(Request req)
        {
            LastTouchedTable = null;
            if (req == null || string.IsNullOrWhiteSpace(req.Cmd)) return Response.Fail("Порожня команда");
            try
            {
                switch (req.Cmd.ToUpperInvariant())
                {
                    case "PING": return Response.Success(new JsonObject { ["time"] = DateTime.Now.ToString("HH:mm:ss") });
                    case "REGISTER": return Register(req);
                    case "LOGIN": return Login(req);
                    case "GET_FREE_ROOMS": return GetFreeRooms(req);
                    case "APPLY": return Apply(req);
                    case "GET_MY_REQUESTS": return GetMyRequests(req);
                    case "GET_REQUESTS": return GetRequests(req);
                    case "APPROVE": return Decide(req, true);
                    case "REJECT": return Decide(req, false);
                    case "CONFIRM_PAYMENT": return ConfirmPayment(req);
                    default: return Response.Fail("Невідома команда: " + req.Cmd);
                }
            }
            catch (ProtocolException ex) { return Response.Fail(ex.Message); }
            catch (SqliteException ex) { return Response.Fail("Помилка БД: " + ex.Message); }
        }

        // ---------- сесії ----------
        private Session RequireSession(SqliteConnection c, Request req)
        {
            if (string.IsNullOrEmpty(req.Token)) throw new ProtocolException("Сесія недійсна: потрібна авторизація");
            using (var cmd = Cmd(c, "SELECT u.Id, u.Role, u.Gender FROM Sessions s JOIN Users u ON u.Id = s.UserId WHERE s.Token = $t",
                       null, P("$t", req.Token)))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) throw new ProtocolException("Сесія недійсна: потрібна авторизація");
                return new Session { UserId = r.GetInt64(0), Role = r.GetString(1), Gender = r.GetString(2) };
            }
        }

        // ---------- REGISTER ----------
        private Response Register(Request req)
        {
            string login = req.GetString("login"), pass = req.GetString("password"),
                   name = req.GetString("fullName"), email = req.GetString("email");
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(name))
                throw new ProtocolException("Заповніть ПІБ та логін");
            if (string.IsNullOrEmpty(pass) || pass.Length < 4)
                throw new ProtocolException("Пароль має містити щонайменше 4 символи");
            if (string.IsNullOrWhiteSpace(email) || !email.Contains("@"))
                throw new ProtocolException("Некоректний email");

            using (var c = _db.Open())
            {
                if (Scalar<long>(c, "SELECT COUNT(*) FROM Users WHERE Login = $l", P("$l", login)) > 0)
                    return Response.Fail("Логін уже зайнятий");
                Exec(c, "INSERT INTO Users (Login, PasswordHash, FullName, StudyGroup, Email, Gender, Role) " +
                        "VALUES ($l, $h, $n, $g, $e, $s, 'Student')",
                    P("$l", login), P("$h", Hash(pass)), P("$n", name), P("$g", req.GetString("group")),
                    P("$e", email), P("$s", req.GetString("gender") ?? "Ч"));
                var id = Scalar<long>(c, "SELECT last_insert_rowid()");
                LastTouchedTable = "Users";
                return Response.Success(new JsonObject { ["userId"] = id, ["message"] = "Реєстрація успішна" });
            }
        }

        // ---------- LOGIN ----------
        private Response Login(Request req)
        {
            string login = req.GetString("login"), pass = req.GetString("password");
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(pass))
                throw new ProtocolException("Введіть логін і пароль");
            using (var c = _db.Open())
            {
                JsonObject user;
                long id;
                using (var cmd = Cmd(c, "SELECT Id, FullName, StudyGroup, Email, Gender, Role FROM Users WHERE Login = $l AND PasswordHash = $h",
                           null, P("$l", login), P("$h", Hash(pass))))
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return Response.Fail("Невірний логін або пароль");
                    id = r.GetInt64(0);
                    user = new JsonObject
                    {
                        ["id"] = id, ["login"] = login, ["fullName"] = r.GetString(1),
                        ["group"] = r.IsDBNull(2) ? "" : r.GetString(2), ["email"] = r.IsDBNull(3) ? "" : r.GetString(3),
                        ["gender"] = r.GetString(4), ["role"] = r.GetString(5)
                    };
                }
                var token = Guid.NewGuid().ToString("N");
                Exec(c, "INSERT INTO Sessions (Token, UserId, CreatedAt) VALUES ($t, $u, $d)",
                    P("$t", token), P("$u", id), P("$d", Now()));
                LastTouchedTable = "Sessions";
                return Response.Success(new JsonObject { ["token"] = token, ["user"] = user });
            }
        }

        // ---------- GET_FREE_ROOMS ----------
        private Response GetFreeRooms(Request req)
        {
            using (var c = _db.Open())
            {
                var s = RequireSession(c, req);
                var dorm = req.GetString("dorm");
                bool all = req.GetString("all") == "true"; // усі кімнати (фільтрацію виконує клієнт)
                string sql = "SELECT Id, DormNumber, Number, Floor, Capacity, FreeBeds, Gender, PricePerMonth FROM Rooms WHERE 1 = 1";
                if (!all) sql += " AND FreeBeds > 0";
                if (!all && s.Role == "Student") sql += " AND Gender = $g";
                if (!string.IsNullOrEmpty(dorm)) sql += " AND DormNumber = $d";
                sql += " ORDER BY DormNumber, Number";
                var arr = new JsonArray();
                using (var cmd = Cmd(c, sql, null, P("$g", s.Gender), P("$d", dorm)))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) arr.Add(RoomJson(r, 0));
                if (arr.Count == 0) return Response.Fail("Місць не знайдено");
                return Response.Success(arr);
            }
        }

        private static JsonObject RoomJson(SqliteDataReader r, int o)
        {
            return new JsonObject
            {
                ["id"] = r.GetInt64(o), ["dormNumber"] = r.GetInt32(o + 1), ["number"] = r.GetString(o + 2),
                ["floor"] = r.GetInt32(o + 3), ["capacity"] = r.GetInt32(o + 4), ["freeBeds"] = r.GetInt32(o + 5),
                ["gender"] = r.GetString(o + 6), ["pricePerMonth"] = r.GetDouble(o + 7)
            };
        }

        // ---------- APPLY ----------
        private Response Apply(Request req)
        {
            int roomId = req.GetInt("roomId");
            using (var c = _db.Open())
            {
                var s = RequireSession(c, req);
                if (s.Role != "Student") return Response.Fail("Подавати заявки може лише студент");
                using (var tx = c.BeginTransaction())
                {
                    if (Scalar<long>(c, "SELECT COUNT(*) FROM Requests WHERE UserId = $u AND Status <> 'Rejected'", tx, P("$u", s.UserId)) > 0)
                    {
                        tx.Rollback();
                        return Response.Fail("У вас уже є активна заявка");
                    }
                    var free = Scalar<long>(c, "SELECT FreeBeds FROM Rooms WHERE Id = $r", tx, P("$r", roomId));
                    if (free <= 0)
                    {
                        tx.Rollback();
                        return Response.Fail("Місце щойно зайняли");
                    }
                    Exec(c, "INSERT INTO Requests (UserId, RoomId, CreatedAt, Status, Benefits) VALUES ($u, $r, $d, 'Pending', $b)", tx,
                        P("$u", s.UserId), P("$r", roomId), P("$d", Now()), P("$b", req.GetString("benefits")));
                    var id = Scalar<long>(c, "SELECT last_insert_rowid()", tx);
                    Exec(c, "UPDATE Rooms SET FreeBeds = FreeBeds - 1 WHERE Id = $r", tx, P("$r", roomId));
                    tx.Commit();
                    LastTouchedTable = "Requests";
                    return Response.Success(new JsonObject { ["requestId"] = id, ["status"] = "Pending" });
                }
            }
        }

        private const string RequestSelect =
            "SELECT q.Id, q.CreatedAt, q.Status, q.Benefits, q.RejectReason, q.Months, " +
            "u.Id, u.FullName, u.StudyGroup, " +
            "r.Id, r.DormNumber, r.Number, r.Floor, r.Capacity, r.FreeBeds, r.Gender, r.PricePerMonth, " +
            "(SELECT ReceiptNumber FROM Payments p WHERE p.RequestId = q.Id) " +
            "FROM Requests q JOIN Users u ON u.Id = q.UserId JOIN Rooms r ON r.Id = q.RoomId ";

        private static JsonObject RequestJson(SqliteDataReader r)
        {
            return new JsonObject
            {
                ["id"] = r.GetInt64(0), ["createdAt"] = r.GetString(1), ["status"] = r.GetString(2),
                ["benefits"] = r.IsDBNull(3) ? "" : r.GetString(3), ["rejectReason"] = r.IsDBNull(4) ? "" : r.GetString(4),
                ["months"] = r.GetInt32(5),
                ["student"] = new JsonObject { ["id"] = r.GetInt64(6), ["fullName"] = r.GetString(7), ["group"] = r.IsDBNull(8) ? "" : r.GetString(8) },
                ["room"] = RoomJson(r, 9),
                ["receiptNumber"] = r.IsDBNull(17) ? "" : r.GetString(17)
            };
        }

        // ---------- GET_MY_REQUESTS ----------
        private Response GetMyRequests(Request req)
        {
            using (var c = _db.Open())
            {
                var s = RequireSession(c, req);
                var arr = new JsonArray();
                using (var cmd = Cmd(c, RequestSelect + "WHERE q.UserId = $u ORDER BY q.Id DESC", null, P("$u", s.UserId)))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) arr.Add(RequestJson(r));
                return Response.Success(arr);
            }
        }

        // ---------- GET_REQUESTS (комендант) ----------
        private Response GetRequests(Request req)
        {
            using (var c = _db.Open())
            {
                var s = RequireSession(c, req);
                if (s.Role != "Warden") return Response.Fail("Недостатньо прав");
                var arr = new JsonArray();
                using (var cmd = Cmd(c, RequestSelect + "ORDER BY q.Id DESC", null))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) arr.Add(RequestJson(r));
                return Response.Success(arr);
            }
        }

        // ---------- APPROVE / REJECT ----------
        private Response Decide(Request req, bool approve)
        {
            int id = req.GetInt("requestId");
            using (var c = _db.Open())
            {
                var s = RequireSession(c, req);
                if (s.Role != "Warden") return Response.Fail("Недостатньо прав");
                var reason = req.GetString("reason");
                if (!approve && string.IsNullOrWhiteSpace(reason)) return Response.Fail("Вкажіть причину відмови");
                using (var tx = c.BeginTransaction())
                {
                    var status = Scalar<string>(c, "SELECT Status FROM Requests WHERE Id = $i", tx, P("$i", id));
                    if (status == null) { tx.Rollback(); return Response.Fail("Заявку не знайдено"); }
                    if (status != "Pending") { tx.Rollback(); return Response.Fail("Заявку вже оброблено"); }
                    if (approve)
                        Exec(c, "UPDATE Requests SET Status = 'Approved' WHERE Id = $i", tx, P("$i", id));
                    else
                    {
                        Exec(c, "UPDATE Requests SET Status = 'Rejected', RejectReason = $r WHERE Id = $i", tx, P("$r", reason), P("$i", id));
                        Exec(c, "UPDATE Rooms SET FreeBeds = FreeBeds + 1 WHERE Id = (SELECT RoomId FROM Requests WHERE Id = $i)", tx, P("$i", id));
                    }
                    tx.Commit();
                }
                LastTouchedTable = "Requests";
                return Response.Success(new JsonObject { ["requestId"] = id, ["status"] = approve ? "Approved" : "Rejected" });
            }
        }

        // ---------- CONFIRM_PAYMENT ----------
        private Response ConfirmPayment(Request req)
        {
            int id = req.GetInt("requestId");
            var receipt = req.GetString("receiptNumber");
            int months = req.Data != null && req.Data.ContainsKey("months") ? req.GetInt("months") : 10;
            if (months < 1 || months > 12) return Response.Fail("Кількість місяців має бути від 1 до 12");
            if (string.IsNullOrWhiteSpace(receipt) || receipt.Trim().Length < 6)
                return Response.Fail("Номер квитанції має містити щонайменше 6 символів");
            using (var c = _db.Open())
            {
                var s = RequireSession(c, req);
                using (var tx = c.BeginTransaction())
                {
                    string status = null; long owner = 0; double price = 0;
                    using (var cmd = Cmd(c, "SELECT q.Status, q.UserId, r.PricePerMonth FROM Requests q JOIN Rooms r ON r.Id = q.RoomId WHERE q.Id = $i",
                               tx, P("$i", id)))
                    using (var r = cmd.ExecuteReader())
                        if (r.Read()) { status = r.GetString(0); owner = r.GetInt64(1); price = r.GetDouble(2); }
                    if (status == null || owner != s.UserId) { tx.Rollback(); return Response.Fail("Заявку не знайдено"); }
                    if (status != "Approved") { tx.Rollback(); return Response.Fail("Заявка ще не погоджена"); }

                    var amount = price * months;
                    var order = "ORD-" + DateTime.Now.ToString("yyyy") + "-" + id.ToString("D5");
                    Exec(c, "INSERT INTO Payments (RequestId, ReceiptNumber, Amount, OrderNumber, PaidAt) VALUES ($i, $n, $a, $o, $d)", tx,
                        P("$i", id), P("$n", receipt.Trim()), P("$a", amount), P("$o", order), P("$d", Now()));
                    Exec(c, "UPDATE Requests SET Status = 'Paid', Months = $m WHERE Id = $i", tx, P("$m", months), P("$i", id));
                    tx.Commit();
                    LastTouchedTable = "Payments";
                    return Response.Success(new JsonObject { ["orderNumber"] = order, ["amount"] = amount, ["status"] = "Paid" });
                }
            }
        }

        private static string Now() { return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }
    }
}

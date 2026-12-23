using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace DormServer.Data
{
    /// <summary>Робота з базою даних SQLite (файл dorm.db поруч з програмою).</summary>
    public class Database
    {
        private readonly string _connectionString;
        public string FilePath { get; }

        public Database(string fileName = "dorm.db")
        {
            FilePath = Path.Combine(AppContext.BaseDirectory, fileName);
            _connectionString = new SqliteConnectionStringBuilder { DataSource = FilePath }.ToString();
        }

        public SqliteConnection Open()
        {
            var c = new SqliteConnection(_connectionString);
            c.Open();
            using (var pragma = c.CreateCommand())
            {
                pragma.CommandText = "PRAGMA foreign_keys = ON;";
                pragma.ExecuteNonQuery();
            }
            return c;
        }

        public static string Hash(string password)
        {
            using (var sha = SHA256.Create())
                return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes("dorm-salt:" + password)));
        }

        /// <summary>Створює таблиці та тестові дані, якщо БД порожня.</summary>
        public void Initialize()
        {
            using (var c = Open())
            {
                Exec(c, @"
CREATE TABLE IF NOT EXISTS Users (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Login TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    FullName TEXT NOT NULL,
    StudyGroup TEXT,
    Email TEXT,
    Gender TEXT NOT NULL DEFAULT 'Ч',
    Role TEXT NOT NULL DEFAULT 'Student'
);
CREATE TABLE IF NOT EXISTS Rooms (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DormNumber INTEGER NOT NULL,
    Number TEXT NOT NULL,
    Floor INTEGER NOT NULL,
    Capacity INTEGER NOT NULL,
    FreeBeds INTEGER NOT NULL CHECK (FreeBeds >= 0),
    Gender TEXT NOT NULL,
    PricePerMonth REAL NOT NULL
);
CREATE TABLE IF NOT EXISTS Requests (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId INTEGER NOT NULL REFERENCES Users(Id),
    RoomId INTEGER NOT NULL REFERENCES Rooms(Id),
    CreatedAt TEXT NOT NULL,
    Status TEXT NOT NULL DEFAULT 'Pending',
    Benefits TEXT,
    RejectReason TEXT,
    Months INTEGER NOT NULL DEFAULT 10
);
CREATE TABLE IF NOT EXISTS Payments (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    RequestId INTEGER NOT NULL REFERENCES Requests(Id),
    ReceiptNumber TEXT NOT NULL,
    Amount REAL NOT NULL,
    OrderNumber TEXT NOT NULL,
    PaidAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS Sessions (
    Token TEXT PRIMARY KEY,
    UserId INTEGER NOT NULL REFERENCES Users(Id),
    CreatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS Logs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    At TEXT NOT NULL,
    Client TEXT,
    Command TEXT,
    Result TEXT
);");
                if (Scalar<long>(c, "SELECT COUNT(*) FROM Users") == 0)
                {
                    Exec(c, "INSERT INTO Users (Login, PasswordHash, FullName, StudyGroup, Email, Gender, Role) VALUES " +
                            "('student', $h, 'Коваль Дмитро', 'КІ-301', 'student@lpnu.ua', 'Ч', 'Student')," +
                            "('admin', $h, 'Петренко Ольга', '-', 'warden@lpnu.ua', 'Ж', 'Warden')," +
                            "('bondar', $h, 'Бондар Іван', 'КІ-302', 'bondar@lpnu.ua', 'Ч', 'Student')," +
                            "('melnyk', $h, 'Мельник Олег', 'КІ-303', 'melnyk@lpnu.ua', 'Ч', 'Student')," +
                            "('tkachuk', $h, 'Ткачук Марія', 'КІ-301', 'tkachuk@lpnu.ua', 'Ж', 'Student')," +
                            "('kravets', $h, 'Кравець Софія', 'КІ-304', 'kravets@lpnu.ua', 'Ж', 'Student')," +
                            "('lysenko', $h, 'Лисенко Артем', 'КІ-302', 'lysenko@lpnu.ua', 'Ч', 'Student')",
                        P("$h", Hash("1234")));
                }
                if (Scalar<long>(c, "SELECT COUNT(*) FROM Rooms") == 0)
                {
                    using (var tx = c.BeginTransaction())
                    {
                        foreach (var dorm in new[] { 5, 8, 11, 12 })
                            for (int floor = 1; floor <= 3; floor++)
                                for (int r = 1; r <= 3; r++)
                                {
                                    int cap = r == 3 ? 2 : 3;
                                    Exec(c, "INSERT INTO Rooms (DormNumber, Number, Floor, Capacity, FreeBeds, Gender, PricePerMonth) " +
                                            "VALUES ($d, $n, $f, $c, $fb, $g, $p)", tx,
                                        P("$d", dorm), P("$n", floor + "0" + r), P("$f", floor), P("$c", cap),
                                        P("$fb", (floor + r + dorm) % (cap + 1)), P("$g", floor == 2 ? "Ж" : "Ч"),
                                        P("$p", dorm == 12 ? 1250.0 : 980.0));
                                }
                        tx.Commit();
                    }
                }
                if (Scalar<long>(c, "SELECT COUNT(*) FROM Requests") == 0) SeedRequests(c);
            }
        }

        /// <summary>Демонстраційні заявки в різних статусах.</summary>
        private static void SeedRequests(SqliteConnection c)
        {
            using (var tx = c.BeginTransaction())
            {
                // (логін студента, гуртожиток, кімната, статус, пільги, причина відмови)
                var seeds = new[]
                {
                    new[] { "bondar", "5", "101", "Pending", "", "" },
                    new[] { "melnyk", "8", "101", "Approved", "Дитина-сирота", "" },
                    new[] { "tkachuk", "5", "201", "Paid", "", "" },
                    new[] { "kravets", "8", "202", "Rejected", "", "Неповний пакет документів" },
                    new[] { "lysenko", "11", "102", "Pending", "Внутрішньо переміщена особа", "" }
                };
                int day = 10;
                foreach (var s in seeds)
                {
                    var userId = Scalar<long>(c, "SELECT Id FROM Users WHERE Login = $l", tx, P("$l", s[0]));
                    var roomId = Scalar<long>(c, "SELECT Id FROM Rooms WHERE DormNumber = $d AND Number = $n", tx,
                        P("$d", int.Parse(s[1])), P("$n", s[2]));
                    Exec(c, "INSERT INTO Requests (UserId, RoomId, CreatedAt, Status, Benefits, RejectReason, Months) " +
                            "VALUES ($u, $r, $d, $s, $b, $rr, 10)", tx,
                        P("$u", userId), P("$r", roomId), P("$d", "2026-11-" + day++ + " 10:15:00"), P("$s", s[3]),
                        P("$b", s[4]), P("$rr", s[5] == "" ? null : s[5]));
                    var reqId = Scalar<long>(c, "SELECT last_insert_rowid()", tx);
                    if (s[3] != "Rejected")
                        Exec(c, "UPDATE Rooms SET FreeBeds = MAX(FreeBeds - 1, 0) WHERE Id = $r", tx, P("$r", roomId));
                    if (s[3] == "Paid")
                        Exec(c, "INSERT INTO Payments (RequestId, ReceiptNumber, Amount, OrderNumber, PaidAt) " +
                                "VALUES ($q, 'KV-2026-000731', 9800, $o, '2026-11-14 12:00:00')", tx,
                            P("$q", reqId), P("$o", "ORD-2026-" + reqId.ToString("D5")));
                }
                tx.Commit();
            }
        }

        // ---------- допоміжні методи ----------
        public static KeyValuePair<string, object> P(string name, object value)
        {
            return new KeyValuePair<string, object>(name, value ?? DBNull.Value);
        }

        public static SqliteCommand Cmd(SqliteConnection c, string sql, SqliteTransaction tx, params KeyValuePair<string, object>[] ps)
        {
            var cmd = c.CreateCommand();
            cmd.CommandText = sql;
            cmd.Transaction = tx;
            foreach (var p in ps) cmd.Parameters.AddWithValue(p.Key, p.Value);
            return cmd;
        }

        public static int Exec(SqliteConnection c, string sql, params KeyValuePair<string, object>[] ps)
        {
            return Exec(c, sql, null, ps);
        }

        public static int Exec(SqliteConnection c, string sql, SqliteTransaction tx, params KeyValuePair<string, object>[] ps)
        {
            using (var cmd = Cmd(c, sql, tx, ps)) return cmd.ExecuteNonQuery();
        }

        public static T Scalar<T>(SqliteConnection c, string sql, params KeyValuePair<string, object>[] ps)
        {
            return Scalar<T>(c, sql, null, ps);
        }

        public static T Scalar<T>(SqliteConnection c, string sql, SqliteTransaction tx, params KeyValuePair<string, object>[] ps)
        {
            using (var cmd = Cmd(c, sql, tx, ps))
            {
                var v = cmd.ExecuteScalar();
                if (v == null || v == DBNull.Value) return default(T);
                return (T)Convert.ChangeType(v, typeof(T));
            }
        }

        /// <summary>Виводить вміст таблиці в консоль (для демонстрації запису в БД).</summary>
        public void PrintTable(string table, string orderBy = "rowid DESC", int limit = 5)
        {
            using (var c = Open())
            using (var cmd = Cmd(c, "SELECT * FROM " + table + " ORDER BY " + orderBy + " LIMIT " + limit, null))
            using (var r = cmd.ExecuteReader())
            {
                var cols = new List<string>();
                for (int i = 0; i < r.FieldCount; i++) cols.Add(r.GetName(i));
                var rows = new List<string[]>();
                while (r.Read())
                {
                    var row = new string[r.FieldCount];
                    for (int i = 0; i < r.FieldCount; i++)
                    {
                        var s = r.IsDBNull(i) ? "NULL" : Convert.ToString(r.GetValue(i));
                        row[i] = s.Length > 22 ? s.Substring(0, 19) + "..." : s;
                    }
                    rows.Add(row);
                }
                var w = new int[cols.Count];
                for (int i = 0; i < cols.Count; i++)
                {
                    w[i] = cols[i].Length;
                    foreach (var row in rows) w[i] = Math.Max(w[i], row[i].Length);
                }
                var old = Console.ForegroundColor;
                Console.ForegroundColor = ConsoleColor.DarkCyan;
                Console.WriteLine("   Таблиця БД «" + table + "» (останні записи):");
                var line = "   +";
                foreach (var x in w) line += new string('-', x + 2) + "+";
                Console.WriteLine(line);
                var head = "   |";
                for (int i = 0; i < cols.Count; i++) head += " " + cols[i].PadRight(w[i]) + " |";
                Console.WriteLine(head);
                Console.WriteLine(line);
                foreach (var row in rows)
                {
                    var s = "   |";
                    for (int i = 0; i < cols.Count; i++) s += " " + row[i].PadRight(w[i]) + " |";
                    Console.WriteLine(s);
                }
                Console.WriteLine(line);
                Console.ForegroundColor = old;
            }
        }
    }
}

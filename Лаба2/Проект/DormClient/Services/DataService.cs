using System;
using System.Collections.ObjectModel;
using System.Linq;
using DormClient.Models;

namespace DormClient.Services
{
    /// <summary>
    /// Джерело даних клієнта. У лабораторній №2 дані тестові (в пам'яті);
    /// у лабораторній №3 методи будуть надсилати TCP-запити на сервер.
    /// </summary>
    public class DataService
    {
        private static DataService _instance;
        public static DataService Instance { get { return _instance ?? (_instance = new DataService()); } }

        private int _nextRequestId = 1001;

        public ObservableCollection<User> Users { get; } = new ObservableCollection<User>();
        public ObservableCollection<Room> Rooms { get; } = new ObservableCollection<Room>();
        public ObservableCollection<SettlementRequest> Requests { get; } = new ObservableCollection<SettlementRequest>();

        public User CurrentUser { get; private set; }

        private DataService()
        {
            Users.Add(new User { Id = 1, Login = "student", FullName = "Коваль Дмитро", Group = "КІ-301", Email = "student@lpnu.ua", Role = UserRole.Student });
            Users.Add(new User { Id = 2, Login = "admin", FullName = "Петренко Ольга", Group = "-", Email = "warden@lpnu.ua", Role = UserRole.Warden });

            int id = 1;
            foreach (var dorm in new[] { 5, 8, 11 })
                for (int floor = 1; floor <= 3; floor++)
                    for (int r = 1; r <= 3; r++)
                    {
                        int cap = r == 3 ? 2 : 3;
                        Rooms.Add(new Room
                        {
                            Id = id++, DormNumber = dorm, Floor = floor, Number = floor + "0" + r,
                            Capacity = cap, FreeBeds = (floor + r + dorm) % (cap + 1),
                            Gender = floor == 2 ? "Ж" : "Ч", PricePerMonth = dorm == 11 ? 1250 : 980
                        });
                    }
        }

        public bool Login(string login, string password)
        {
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
                throw new ArgumentException("Введіть логін і пароль");
            // Тестовий пароль для всіх користувачів: 1234
            var user = Users.FirstOrDefault(u => u.Login == login.Trim());
            if (user == null || password != "1234") return false;
            CurrentUser = user;
            return true;
        }

        public void Register(User user, string password)
        {
            if (string.IsNullOrWhiteSpace(user.FullName) || string.IsNullOrWhiteSpace(user.Login))
                throw new ArgumentException("Заповніть ПІБ та логін");
            if (string.IsNullOrEmpty(password) || password.Length < 4)
                throw new ArgumentException("Пароль має містити щонайменше 4 символи");
            if (string.IsNullOrWhiteSpace(user.Email) || !user.Email.Contains("@"))
                throw new FormatException("Некоректний email");
            if (Users.Any(u => u.Login == user.Login))
                throw new InvalidOperationException("Логін уже зайнятий");
            user.Id = Users.Max(u => u.Id) + 1;
            user.Role = UserRole.Student;
            Users.Add(user);
        }

        public SettlementRequest Apply(Room room, string benefits)
        {
            if (room == null) throw new ArgumentNullException(nameof(room), "Оберіть кімнату");
            if (room.FreeBeds <= 0) throw new InvalidOperationException("Місце щойно зайняли");
            if (Requests.Any(r => r.Student == CurrentUser && r.Status != RequestStatus.Rejected))
                throw new InvalidOperationException("У вас уже є активна заявка");
            room.FreeBeds--;
            var req = new SettlementRequest { Id = _nextRequestId++, Student = CurrentUser, Room = room, Benefits = benefits };
            Requests.Add(req);
            return req;
        }

        public void Approve(SettlementRequest r)
        {
            if (r.Status != RequestStatus.Pending) throw new InvalidOperationException("Заявку вже оброблено");
            r.Status = RequestStatus.Approved;
        }

        public void Reject(SettlementRequest r, string reason)
        {
            if (r.Status != RequestStatus.Pending) throw new InvalidOperationException("Заявку вже оброблено");
            r.RejectReason = reason;
            r.Status = RequestStatus.Rejected;
            r.Room.FreeBeds++;
        }

        public void ConfirmPayment(SettlementRequest r, string receipt)
        {
            if (r.Status != RequestStatus.Approved) throw new InvalidOperationException("Заявка ще не погоджена");
            if (string.IsNullOrWhiteSpace(receipt) || receipt.Trim().Length < 6)
                throw new FormatException("Номер квитанції має містити щонайменше 6 символів");
            r.ReceiptNumber = receipt.Trim();
            r.Status = RequestStatus.Paid;
        }
    }
}

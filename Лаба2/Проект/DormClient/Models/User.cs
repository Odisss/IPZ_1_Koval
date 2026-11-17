using System;

namespace DormClient.Models
{
    public enum UserRole { Student, Warden }

    public class User : BaseModel
    {
        private int _id;
        private string _login;
        private string _fullName;
        private string _group;
        private string _email;
        private string _gender = "Ч";
        private UserRole _role;

        public int Id { get { return _id; } set { Set(ref _id, value); } }

        public string Login
        {
            get { return _login; }
            set
            {
                if (value != null && value.Contains(" "))
                    throw new ArgumentException("Логін не може містити пробіли");
                Set(ref _login, value);
            }
        }

        public string FullName { get { return _fullName; } set { Set(ref _fullName, value); } }
        public string Group { get { return _group; } set { Set(ref _group, value); } }
        public string Email { get { return _email; } set { Set(ref _email, value); } }
        public string Gender { get { return _gender; } set { Set(ref _gender, value); } }

        public UserRole Role
        {
            get { return _role; }
            set { if (Set(ref _role, value)) OnPropertyChanged(nameof(RoleName)); }
        }

        public string RoleName { get { return Role == UserRole.Warden ? "Комендант" : "Студент"; } }
    }
}

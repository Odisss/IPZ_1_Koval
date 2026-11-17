namespace DormClient.Models
{
    public class Room : BaseModel
    {
        private int _id;
        private int _dormNumber;
        private string _number;
        private int _floor;
        private int _capacity;
        private int _freeBeds;
        private string _gender;
        private decimal _pricePerMonth;

        public int Id { get { return _id; } set { Set(ref _id, value); } }
        public int DormNumber { get { return _dormNumber; } set { Set(ref _dormNumber, value); } }
        public string Number { get { return _number; } set { Set(ref _number, value); } }
        public int Floor { get { return _floor; } set { Set(ref _floor, value); } }
        public int Capacity { get { return _capacity; } set { Set(ref _capacity, value); } }

        public int FreeBeds
        {
            get { return _freeBeds; }
            set { if (Set(ref _freeBeds, value)) OnPropertyChanged(nameof(Occupancy)); }
        }

        public string Gender { get { return _gender; } set { Set(ref _gender, value); } }
        public decimal PricePerMonth { get { return _pricePerMonth; } set { Set(ref _pricePerMonth, value); } }

        public string Occupancy { get { return (Capacity - FreeBeds) + " / " + Capacity; } }
        public string Title { get { return "Гуртожиток №" + DormNumber + ", кімн. " + Number; } }
    }
}

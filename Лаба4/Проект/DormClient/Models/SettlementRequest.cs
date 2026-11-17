using System;

namespace DormClient.Models
{
    public enum RequestStatus { Pending, Approved, Rejected, Paid }

    /// <summary>Заявка студента на поселення.</summary>
    public class SettlementRequest : BaseModel
    {
        private int _id;
        private User _student;
        private Room _room;
        private DateTime _createdAt = DateTime.Now;
        private RequestStatus _status = RequestStatus.Pending;
        private string _benefits;
        private string _rejectReason;
        private string _receiptNumber;
        private int _months = 10;

        public int Id { get { return _id; } set { Set(ref _id, value); } }
        public User Student { get { return _student; } set { Set(ref _student, value); } }
        public Room Room { get { return _room; } set { Set(ref _room, value); } }
        public DateTime CreatedAt { get { return _createdAt; } set { Set(ref _createdAt, value); } }

        public RequestStatus Status
        {
            get { return _status; }
            set { if (Set(ref _status, value)) OnPropertyChanged(nameof(StatusName)); }
        }

        public string Benefits { get { return _benefits; } set { Set(ref _benefits, value); } }
        public string RejectReason { get { return _rejectReason; } set { Set(ref _rejectReason, value); } }
        public string ReceiptNumber { get { return _receiptNumber; } set { Set(ref _receiptNumber, value); } }

        public int Months
        {
            get { return _months; }
            set
            {
                if (value < 1 || value > 12)
                    throw new ArgumentOutOfRangeException(nameof(Months), "Кількість місяців має бути від 1 до 12");
                if (Set(ref _months, value)) OnPropertyChanged(nameof(TotalPrice));
            }
        }

        public decimal TotalPrice { get { return Room == null ? 0 : Room.PricePerMonth * Months; } }

        public string StatusName
        {
            get
            {
                switch (Status)
                {
                    case RequestStatus.Approved: return "Погоджено";
                    case RequestStatus.Rejected: return "Відхилено";
                    case RequestStatus.Paid: return "Оплачено";
                    default: return "На розгляді";
                }
            }
        }
    }
}

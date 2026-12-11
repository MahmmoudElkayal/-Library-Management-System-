using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels
{
    public class BorrowListItemViewModel
    {
        public int Id { get; set; }
        public int BookId { get; set; }
        public string BookTitle { get; set; } = string.Empty;
        public string MemberId { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public DateTime RequestedDate { get; set; }
        public DateTime? BorrowDate { get; set; }
        public DateTime? DueDate { get; set; }
        public DateTime? ReturnDate { get; set; }
        public BorrowStatus Status { get; set; }
        public int RenewalCount { get; set; }
        public bool CanRenew { get; set; }
    }

    public class MyBorrowsViewModel
    {
        public int LoanPeriodDays { get; set; } = 14;
        public List<BorrowListItemViewModel> Records { get; set; } = new();
    }

    public class PendingRequestsViewModel
    {
        public List<BorrowListItemViewModel> Requests { get; set; } = new();
    }
}

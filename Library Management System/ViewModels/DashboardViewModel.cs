using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels
{
    public class DashboardViewModel
    {
        public int TotalBooks { get; set; }
        public int AvailableBooksCount { get; set; }
        public int TotalCopies { get; set; }
        public int TotalAuthors { get; set; }
        public int TotalCategories { get; set; }
        public int TotalMembers { get; set; }
        public int ActiveBorrowsCount { get; set; }
        public int PendingRequestsCount { get; set; }
        public int OverdueBorrowsCount { get; set; }
        public int UnpaidFinesCount { get; set; }
        public decimal TotalUnpaidFinesAmount { get; set; }
        public int LoanPeriodDays { get; set; } = 14;

        public List<BorrowRecord> RecentPendingRequests { get; set; } = new();
        public List<BorrowRecord> RecentOverdueBorrows { get; set; } = new();
    }
}

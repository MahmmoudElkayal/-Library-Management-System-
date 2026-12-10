using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels
{
    public class BorrowFilterViewModel
    {
        public string? Search { get; set; }
        public BorrowStatus? Status { get; set; }
        public bool OverdueOnly { get; set; }
        public PagedResult<BorrowRecord> Records { get; set; } = new();
        public int LoanPeriodDays { get; set; } = 14;
        public decimal DailyFineRate { get; set; } = 1.00m;
    }
}

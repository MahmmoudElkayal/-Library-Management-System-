using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels
{
    public class MemberSummaryItem
    {
        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Address { get; set; }
        public string? ProfileImage { get; set; }
        public int ActiveBorrowsCount { get; set; }
        public int TotalBorrowsCount { get; set; }
        public decimal UnpaidFinesTotal { get; set; }
        public bool IsAdmin { get; set; }
    }

    public class MemberListViewModel
    {
        public string? Search { get; set; }
        public PagedResult<MemberSummaryItem> Members { get; set; } = new();
    }

    public class MemberDetailsViewModel
    {
        public LibraryMember Member { get; set; } = new();
        public bool IsAdmin { get; set; }
        public List<BorrowRecord> BorrowHistory { get; set; } = new();
        public List<Fine> Fines { get; set; } = new();
        public decimal TotalUnpaidFines { get; set; }
    }
}

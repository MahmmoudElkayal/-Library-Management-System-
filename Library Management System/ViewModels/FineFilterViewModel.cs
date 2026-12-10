using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels
{
    public class FineFilterViewModel
    {
        public string? Search { get; set; }
        public bool? IsPaid { get; set; }
        public PagedResult<Fine> Fines { get; set; } = new();
        public decimal TotalUnpaidAmount { get; set; }
    }
}

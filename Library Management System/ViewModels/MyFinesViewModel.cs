using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels
{
    public class MyFinesViewModel
    {
        public List<Fine> Fines { get; set; } = new();
        public decimal TotalUnpaidAmount { get; set; }
        public decimal TotalPaidAmount { get; set; }
    }
}

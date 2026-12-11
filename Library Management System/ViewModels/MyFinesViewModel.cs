namespace LibraryManagementSystem.ViewModels
{
    public class MyFinesViewModel
    {
        public List<FineListItemViewModel> Fines { get; set; } = new();
        public decimal TotalUnpaidAmount { get; set; }
        public decimal TotalPaidAmount { get; set; }
    }
}

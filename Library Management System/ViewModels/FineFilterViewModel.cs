namespace LibraryManagementSystem.ViewModels
{
    public class FineFilterViewModel
    {
        public string? Search { get; set; }
        public bool? IsPaid { get; set; }
        public PagedResult<FineListItemViewModel> Fines { get; set; } = new();
        public decimal TotalUnpaidAmount { get; set; }
    }
}

namespace LibraryManagementSystem.ViewModels
{
    public class FineListItemViewModel
    {
        public int Id { get; set; }
        public int BorrowRecordId { get; set; }
        public string? BookTitle { get; set; }
        public string MemberId { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public bool IsPaid { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime? PaidDate { get; set; }
        public string? Reason { get; set; }
    }
}

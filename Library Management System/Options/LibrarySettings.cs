namespace LibraryManagementSystem.Options
{
    public class LibrarySettings
    {
        public int LoanPeriodDays { get; set; } = 14;
        public decimal DailyFineRate { get; set; } = 1.00m;
        public int MaxActiveBorrowsPerMember { get; set; } = 5;
        public bool BlockBorrowIfUnpaidFines { get; set; } = true;
    }
}

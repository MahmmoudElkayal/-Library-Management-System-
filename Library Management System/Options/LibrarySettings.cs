namespace LibraryManagementSystem.Options
{
    public class LibrarySettings
    {
        public int LoanPeriodDays { get; set; } = 14;
        public decimal DailyFineRate { get; set; } = 1.00m;
        public int MaxActiveBorrowsPerMember { get; set; } = 5;
        public bool BlockBorrowIfUnpaidFines { get; set; } = true;
        public int MaxRenewalsPerBorrow { get; set; } = 1;
        public int ReservationHoldHours { get; set; } = 48;
        public bool EnableOverdueBackgroundJob { get; set; } = true;
        public int OverdueCheckIntervalMinutes { get; set; } = 60;
        public int DueSoonReminderHours { get; set; } = 24;
    }
}

using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels
{
    public class ReservationListItemViewModel
    {
        public int Id { get; set; }
        public int BookId { get; set; }
        public string BookTitle { get; set; } = string.Empty;
        public string MemberId { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public DateTime ReservedAtUtc { get; set; }
        public DateTime? ExpiresAtUtc { get; set; }
        public ReservationStatus Status { get; set; }
    }

    public class MyReservationsViewModel
    {
        public List<ReservationListItemViewModel> Reservations { get; set; } = new();
    }

    public class AdminReservationsViewModel
    {
        public List<ReservationListItemViewModel> Reservations { get; set; } = new();
    }
}

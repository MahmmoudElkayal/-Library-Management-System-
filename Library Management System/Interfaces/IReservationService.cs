using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IReservationService
    {
        Task<MyReservationsViewModel> GetMemberReservationsAsync(string memberId);
        Task<AdminReservationsViewModel> GetAllReservationsAsync();
        Task<ServiceResult> ReserveBookAsync(int bookId, string memberId);
        Task<ServiceResult> CancelReservationAsync(int reservationId, string memberId);
        Task<ServiceResult> AdminExpireOrCancelAsync(int reservationId);
    }
}

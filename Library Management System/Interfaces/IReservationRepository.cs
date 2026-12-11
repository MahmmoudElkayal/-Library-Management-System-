using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Interfaces
{
    public interface IReservationRepository : IRepository<BookReservation>
    {
        Task<List<BookReservation>> GetByMemberIdAsync(string memberId);
        Task<List<BookReservation>> GetAllWithDetailsAsync();
        Task<bool> HasActiveReservationAsync(int bookId, string memberId);
        Task<bool> HasActiveReservationForBookAsync(int bookId);
        Task<bool> HasAnyReservationsForBookAsync(int bookId);
        Task<BookReservation?> GetActiveReservationTrackedAsync(int bookId, string memberId);
        Task<List<BookReservation>> GetActiveByBookIdTrackedAsync(int bookId);
        Task<BookReservation?> GetNextActiveForBookAsync(int bookId);
        Task<int> GetActiveCountForBookAsync(int bookId);
        Task<Dictionary<int, int>> GetActiveCountsByBookIdsAsync(IEnumerable<int> bookIds);
        Task<List<BookReservation>> GetExpiredActiveReservationsAsync(DateTime utcNow);
    }
}

using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Repositories
{
    public class ReservationRepository : Repository<BookReservation>, IReservationRepository
    {
        public ReservationRepository(LibraryDbContext ctx) : base(ctx)
        {
        }

        public Task<List<BookReservation>> GetByMemberIdAsync(string memberId) =>
            context.BookReservations
                .AsNoTracking()
                .Include(r => r.Book)
                .Include(r => r.Member)
                .Where(r => r.MemberId == memberId)
                .OrderByDescending(r => r.ReservedAtUtc)
                .ToListAsync();

        public Task<List<BookReservation>> GetAllWithDetailsAsync() =>
            context.BookReservations
                .AsNoTracking()
                .Include(r => r.Book)
                .Include(r => r.Member)
                .OrderByDescending(r => r.ReservedAtUtc)
                .ToListAsync();

        public Task<bool> HasActiveReservationAsync(int bookId, string memberId) =>
            context.BookReservations.AnyAsync(r =>
                r.BookId == bookId &&
                r.MemberId == memberId &&
                r.Status == ReservationStatus.Active);

        public Task<bool> HasActiveReservationForBookAsync(int bookId) =>
            context.BookReservations.AnyAsync(r =>
                r.BookId == bookId &&
                r.Status == ReservationStatus.Active);

        public Task<bool> HasAnyReservationsForBookAsync(int bookId) =>
            context.BookReservations.AnyAsync(r => r.BookId == bookId);

        public Task<BookReservation?> GetActiveReservationTrackedAsync(int bookId, string memberId) =>
            context.BookReservations
                .FirstOrDefaultAsync(r =>
                    r.BookId == bookId &&
                    r.MemberId == memberId &&
                    r.Status == ReservationStatus.Active);

        public Task<List<BookReservation>> GetActiveByBookIdTrackedAsync(int bookId) =>
            context.BookReservations
                .Where(r => r.BookId == bookId && r.Status == ReservationStatus.Active)
                .ToListAsync();

        public Task<BookReservation?> GetNextActiveForBookAsync(int bookId) =>
            context.BookReservations
                .Include(r => r.Book)
                .Include(r => r.Member)
                .Where(r => r.BookId == bookId && r.Status == ReservationStatus.Active)
                .OrderBy(r => r.ReservedAtUtc)
                .FirstOrDefaultAsync();

        public Task<int> GetActiveCountForBookAsync(int bookId) =>
            context.BookReservations.CountAsync(r =>
                r.BookId == bookId &&
                r.Status == ReservationStatus.Active);

        public async Task<Dictionary<int, int>> GetActiveCountsByBookIdsAsync(IEnumerable<int> bookIds)
        {
            var ids = bookIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<int, int>();
            }

            var rows = await context.BookReservations
                .AsNoTracking()
                .Where(r => ids.Contains(r.BookId) && r.Status == ReservationStatus.Active)
                .GroupBy(r => r.BookId)
                .Select(g => new { BookId = g.Key, Count = g.Count() })
                .ToListAsync();

            return rows.ToDictionary(r => r.BookId, r => r.Count);
        }

        public Task<List<BookReservation>> GetExpiredActiveReservationsAsync(DateTime utcNow) =>
            context.BookReservations
                .Where(r =>
                    r.Status == ReservationStatus.Active &&
                    r.ExpiresAtUtc != null &&
                    r.ExpiresAtUtc < utcNow)
                .ToListAsync();
    }
}

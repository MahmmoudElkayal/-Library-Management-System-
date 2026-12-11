using System.Linq.Expressions;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Repositories
{
    public class BorrowRepository : Repository<BorrowRecord>, IBorrowRepository
    {
        public BorrowRepository(LibraryDbContext ctx) : base(ctx)
        {
        }

        public Task<List<BorrowRecord>> GetAllWithDetailsAsync() =>
            context.BorrowRecords
                .AsNoTracking()
                .Include(br => br.Book)
                .Include(br => br.Member)
                .OrderByDescending(br => br.RequestedDate)
                .ToListAsync();

        public Task<BorrowRecord?> GetByIdWithDetailsAsync(int id) =>
            context.BorrowRecords
                .Include(br => br.Book)
                .Include(br => br.Member)
                .FirstOrDefaultAsync(br => br.Id == id);

        public Task<List<BorrowRecord>> GetByMemberIdAsync(string memberId) =>
            context.BorrowRecords
                .AsNoTracking()
                .Include(br => br.Book)
                .Include(br => br.Member)
                .Where(br => br.MemberId == memberId)
                .OrderByDescending(br => br.RequestedDate)
                .ToListAsync();

        public Task<List<BorrowRecord>> GetPendingRequestsAsync() =>
            context.BorrowRecords
                .AsNoTracking()
                .Include(br => br.Book)
                .Include(br => br.Member)
                .Where(br => br.Status == BorrowStatus.Pending)
                .OrderBy(br => br.RequestedDate)
                .ToListAsync();

        public Task<bool> HasActiveOrPendingBorrowAsync(int bookId, string memberId) =>
            context.BorrowRecords.AnyAsync(br =>
                br.BookId == bookId &&
                br.MemberId == memberId &&
                (br.Status == BorrowStatus.Pending || br.Status == BorrowStatus.Borrowed));

        public Task<bool> HasRecordsForBookAsync(int bookId) =>
            context.BorrowRecords.AnyAsync(br => br.BookId == bookId);

        public Task<PagedResult<BorrowRecord>> SearchPagedAsync(
            string? search,
            BorrowStatus? status,
            bool overdueOnly,
            int loanPeriodDays,
            int page,
            int pageSize)
        {
            var query = context.BorrowRecords
                .AsNoTracking()
                .Include(br => br.Book)
                .Include(br => br.Member)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(br =>
                    (br.Book != null && br.Book.Title.Contains(term)) ||
                    (br.Member != null && br.Member.UserName != null && br.Member.UserName.Contains(term)));
            }

            if (status.HasValue)
            {
                query = query.Where(br => br.Status == status.Value);
            }

            if (overdueOnly)
            {
                query = query.Where(BuildOverduePredicate(loanPeriodDays));
            }

            query = query.OrderByDescending(br => br.RequestedDate);
            return ToPagedResultAsync(query, page, pageSize);
        }

        public Task<int> GetActiveOrPendingCountForMemberAsync(string memberId) =>
            context.BorrowRecords.CountAsync(br =>
                br.MemberId == memberId &&
                (br.Status == BorrowStatus.Pending || br.Status == BorrowStatus.Borrowed));

        public async Task<(int Active, int Pending, int Overdue)> GetBorrowStatsAsync(int loanPeriodDays)
        {
            int active = await context.BorrowRecords.CountAsync(br => br.Status == BorrowStatus.Borrowed);
            int pending = await context.BorrowRecords.CountAsync(br => br.Status == BorrowStatus.Pending);
            int overdue = await context.BorrowRecords.CountAsync(BuildOverduePredicate(loanPeriodDays));
            return (active, pending, overdue);
        }

        public Task<List<BorrowRecord>> GetRecentOverdueBorrowsAsync(int loanPeriodDays, int count) =>
            context.BorrowRecords
                .AsNoTracking()
                .Include(br => br.Book)
                .Include(br => br.Member)
                .Where(BuildOverduePredicate(loanPeriodDays))
                .OrderBy(br => br.DueDate ?? br.BorrowDate)
                .Take(count)
                .ToListAsync();

        public Task<List<BorrowRecord>> GetRecentPendingRequestsAsync(int count) =>
            context.BorrowRecords
                .AsNoTracking()
                .Include(br => br.Book)
                .Include(br => br.Member)
                .Where(br => br.Status == BorrowStatus.Pending)
                .OrderBy(br => br.RequestedDate)
                .Take(count)
                .ToListAsync();

        public Task<List<BorrowRecord>> GetUnnotifiedOverdueBorrowsAsync(int loanPeriodDays) =>
            context.BorrowRecords
                .Include(br => br.Book)
                .Include(br => br.Member)
                .Where(br => !br.OverdueNotificationSent)
                .Where(BuildOverduePredicate(loanPeriodDays))
                .ToListAsync();

        public Task<List<BorrowRecord>> GetUnnotifiedDueSoonBorrowsAsync(int loanPeriodDays, int dueSoonHours)
        {
            var now = DateTime.UtcNow;
            var threshold = now.AddHours(Math.Max(1, dueSoonHours));

            return context.BorrowRecords
                .Include(br => br.Book)
                .Include(br => br.Member)
                .Where(br => br.Status == BorrowStatus.Borrowed && !br.DueSoonNotificationSent)
                .Where(br =>
                    (br.DueDate != null && br.DueDate >= now && br.DueDate <= threshold) ||
                    (br.DueDate == null &&
                     br.BorrowDate != null &&
                     br.BorrowDate.Value.AddDays(loanPeriodDays) >= now &&
                     br.BorrowDate.Value.AddDays(loanPeriodDays) <= threshold))
                .ToListAsync();
        }

        public async Task<Dictionary<string, (int ActiveCount, int TotalCount)>> GetMemberBorrowCountsAsync(IEnumerable<string> memberIds)
        {
            var ids = memberIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<string, (int, int)>();
            }

            var rows = await context.BorrowRecords
                .AsNoTracking()
                .Where(br => ids.Contains(br.MemberId))
                .GroupBy(br => br.MemberId)
                .Select(g => new
                {
                    MemberId = g.Key,
                    ActiveCount = g.Count(br => br.Status == BorrowStatus.Borrowed || br.Status == BorrowStatus.Pending),
                    TotalCount = g.Count()
                })
                .ToListAsync();

            return rows.ToDictionary(r => r.MemberId, r => (r.ActiveCount, r.TotalCount));
        }

        private static Expression<Func<BorrowRecord, bool>> BuildOverduePredicate(int loanPeriodDays)
        {
            var now = DateTime.UtcNow;
            var cutoff = now.AddDays(-loanPeriodDays);
            return br => br.Status == BorrowStatus.Borrowed &&
                         ((br.DueDate != null && br.DueDate < now) ||
                          (br.DueDate == null && br.BorrowDate != null && br.BorrowDate < cutoff));
        }
    }
}

using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Repositories
{
    public class FineRepository : Repository<Fine>, IFineRepository
    {
        public FineRepository(LibraryDbContext ctx) : base(ctx)
        {
        }

        public Task<List<Fine>> GetAllWithDetailsAsync() =>
            context.Fines
                .AsNoTracking()
                .Include(f => f.Member)
                .Include(f => f.BorrowRecord)
                    .ThenInclude(br => br!.Book)
                .OrderByDescending(f => f.Id)
                .ToListAsync();

        public Task<List<Fine>> GetByMemberIdAsync(string memberId) =>
            context.Fines
                .AsNoTracking()
                .Include(f => f.Member)
                .Include(f => f.BorrowRecord)
                    .ThenInclude(br => br!.Book)
                .Where(f => f.MemberId == memberId)
                .OrderByDescending(f => f.Id)
                .ToListAsync();

        public Task<PagedResult<Fine>> SearchPagedAsync(
            string? search,
            bool? isPaid,
            int page,
            int pageSize)
        {
            var query = context.Fines
                .AsNoTracking()
                .Include(f => f.Member)
                .Include(f => f.BorrowRecord)
                    .ThenInclude(br => br!.Book)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(f =>
                    (f.Member != null && f.Member.UserName != null && f.Member.UserName.Contains(term)) ||
                    (f.BorrowRecord != null && f.BorrowRecord.Book != null && f.BorrowRecord.Book.Title.Contains(term)) ||
                    (f.Reason != null && f.Reason.Contains(term)));
            }

            if (isPaid.HasValue)
            {
                query = query.Where(f => f.IsPaid == isPaid.Value);
            }

            query = query.OrderByDescending(f => f.Id);
            return ToPagedResultAsync(query, page, pageSize);
        }

        public Task<bool> HasUnpaidFinesAsync(string memberId) =>
            context.Fines.AnyAsync(f => f.MemberId == memberId && !f.IsPaid);

        public async Task<(int UnpaidCount, decimal TotalUnpaidAmount)> GetUnpaidStatsAsync()
        {
            int unpaidCount = await context.Fines.CountAsync(f => !f.IsPaid);
            decimal totalUnpaid = await context.Fines
                .Where(f => !f.IsPaid)
                .SumAsync(f => (decimal?)f.Amount) ?? 0m;
            return (unpaidCount, totalUnpaid);
        }

        public async Task<decimal> GetTotalUnpaidAmountForMemberAsync(string memberId) =>
            await context.Fines
                .Where(f => f.MemberId == memberId && !f.IsPaid)
                .SumAsync(f => (decimal?)f.Amount) ?? 0m;

        public async Task<Dictionary<string, decimal>> GetUnpaidTotalsByMembersAsync(IEnumerable<string> memberIds)
        {
            var ids = memberIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<string, decimal>();
            }

            var rows = await context.Fines
                .AsNoTracking()
                .Where(f => ids.Contains(f.MemberId) && !f.IsPaid)
                .GroupBy(f => f.MemberId)
                .Select(g => new
                {
                    MemberId = g.Key,
                    TotalUnpaid = g.Sum(f => f.Amount)
                })
                .ToListAsync();

            return rows.ToDictionary(r => r.MemberId, r => r.TotalUnpaid);
        }
    }
}

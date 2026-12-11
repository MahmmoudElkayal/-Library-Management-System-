using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Repositories
{
    public class AuthorRepository : Repository<Author>, IAuthorRepository
    {
        public AuthorRepository(LibraryDbContext ctx) : base(ctx)
        {
        }

        public Task<int> CountAsync() => context.Authors.CountAsync();

        public async Task<Dictionary<int, int>> GetBookCountsByAuthorIdsAsync(IEnumerable<int> authorIds)
        {
            var ids = authorIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<int, int>();
            }

            return await context.Books
                .AsNoTracking()
                .Where(b => ids.Contains(b.AuthorId))
                .GroupBy(b => b.AuthorId)
                .Select(g => new { AuthorId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.AuthorId, x => x.Count);
        }

        public Task<int> GetBookCountAsync(int authorId) =>
            context.Books.CountAsync(b => b.AuthorId == authorId);

        public Task<PagedResult<Author>> SearchPagedAsync(string? search, int page, int pageSize)
        {
            var query = context.Authors.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(a => a.Name.Contains(term)
                    || (a.Bio != null && a.Bio.Contains(term)));
            }

            return ToPagedResultAsync(query.OrderBy(a => a.Name), page, pageSize);
        }
    }
}

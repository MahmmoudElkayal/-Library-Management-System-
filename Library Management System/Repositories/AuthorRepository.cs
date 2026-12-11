using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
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
    }
}

using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Repositories
{
    public class CategoryRepository : Repository<Category>, ICategoryRepository
    {
        public CategoryRepository(LibraryDbContext ctx) : base(ctx)
        {
        }

        public Task<int> CountAsync() => context.Categories.CountAsync();

        public async Task<Dictionary<int, int>> GetBookCountsByCategoryIdsAsync(IEnumerable<int> categoryIds)
        {
            var ids = categoryIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<int, int>();
            }

            return await context.Books
                .AsNoTracking()
                .Where(b => ids.Contains(b.CategoryId))
                .GroupBy(b => b.CategoryId)
                .Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count);
        }

        public Task<int> GetBookCountAsync(int categoryId) =>
            context.Books.CountAsync(b => b.CategoryId == categoryId);
    }
}

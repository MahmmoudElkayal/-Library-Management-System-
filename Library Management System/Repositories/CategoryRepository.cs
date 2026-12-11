using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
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

        public Task<PagedResult<Category>> SearchPagedAsync(string? search, int page, int pageSize)
        {
            var query = context.Categories.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(c => c.Name.Contains(term)
                    || (c.Description != null && c.Description.Contains(term)));
            }

            return ToPagedResultAsync(query.OrderBy(c => c.Name), page, pageSize);
        }
    }
}

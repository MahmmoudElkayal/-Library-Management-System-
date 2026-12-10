using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Repositories
{
    public class BookRepository : Repository<Book>, IBookRepository
    {
        public BookRepository(LibraryDbContext ctx) : base(ctx)
        {
        }

        public Task<List<Book>> GetAllWithDetailsAsync() =>
            context.Books
                .AsNoTracking()
                .Include(b => b.Author)
                .Include(b => b.Category)
                .OrderBy(b => b.Title)
                .ToListAsync();

        public Task<Book?> GetByIdWithDetailsAsync(int id) =>
            context.Books
                .Include(b => b.Author)
                .Include(b => b.Category)
                .FirstOrDefaultAsync(b => b.Id == id);

        public Task<bool> HasBooksByAuthorAsync(int authorId) =>
            context.Books.AnyAsync(b => b.AuthorId == authorId);

        public Task<bool> HasBooksInCategoryAsync(int categoryId) =>
            context.Books.AnyAsync(b => b.CategoryId == categoryId);

        public Task<PagedResult<Book>> SearchPagedAsync(
            string? search,
            int? categoryId,
            int? authorId,
            bool availableOnly,
            int page,
            int pageSize)
        {
            var query = context.Books
                .AsNoTracking()
                .Include(b => b.Author)
                .Include(b => b.Category)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(b =>
                    b.Title.Contains(term) ||
                    (b.ISBN != null && b.ISBN.Contains(term)) ||
                    (b.Author != null && b.Author.Name.Contains(term)));
            }

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(b => b.CategoryId == categoryId.Value);
            }

            if (authorId.HasValue && authorId.Value > 0)
            {
                query = query.Where(b => b.AuthorId == authorId.Value);
            }

            if (availableOnly)
            {
                query = query.Where(b => b.AvailableCopies > 0);
            }

            query = query.OrderBy(b => b.Title);
            return ToPagedResultAsync(query, page, pageSize);
        }

        public Task<List<Book>> GetAvailableBooksAsync() =>
            context.Books
                .AsNoTracking()
                .Where(b => b.AvailableCopies > 0)
                .OrderBy(b => b.Title)
                .ToListAsync();

        public async Task<(int TotalBooks, int AvailableBooks, int TotalCopies)> GetInventoryStatsAsync()
        {
            int totalBooks = await context.Books.CountAsync();
            int availableBooks = await context.Books.CountAsync(b => b.AvailableCopies > 0);
            int totalCopies = await context.Books.SumAsync(b => (int?)b.TotalCopies) ?? 0;
            return (totalBooks, availableBooks, totalCopies);
        }
    }
}

using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels
{
    public class BookCatalogViewModel
    {
        public string? Search { get; set; }
        public int? CategoryId { get; set; }
        public int? AuthorId { get; set; }
        public bool AvailableOnly { get; set; }
        public PagedResult<Book> Books { get; set; } = new();
        public List<Category> Categories { get; set; } = new();
        public List<Author> Authors { get; set; } = new();
    }
}

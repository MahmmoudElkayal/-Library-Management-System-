namespace LibraryManagementSystem.ViewModels
{
    public class BookCatalogViewModel
    {
        public string? Search { get; set; }
        public int? CategoryId { get; set; }
        public int? AuthorId { get; set; }
        public bool AvailableOnly { get; set; }
        public bool IncludeArchived { get; set; }
        public PagedResult<BookListItemViewModel> Books { get; set; } = new();
        public List<LookupItemViewModel> Categories { get; set; } = new();
        public List<LookupItemViewModel> Authors { get; set; } = new();
    }
}

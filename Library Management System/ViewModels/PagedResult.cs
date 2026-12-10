namespace LibraryManagementSystem.ViewModels
{
    public class PagedResult<T>
    {
        public List<T> Items { get; set; } = new();
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalCount { get; set; }
        public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        public bool HasPrevious => Page > 1;
        public bool HasNext => Page < TotalPages;
    }

    public class PaginationViewModel
    {
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public bool HasPrevious { get; set; }
        public bool HasNext { get; set; }
        public int TotalCount { get; set; }
        public string Controller { get; set; } = string.Empty;
        public string Action { get; set; } = "Index";
        public Dictionary<string, string?> RouteValues { get; set; } = new();
    }
}

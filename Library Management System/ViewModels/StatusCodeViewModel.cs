namespace LibraryManagementSystem.ViewModels
{
    public class StatusCodeViewModel
    {
        public int StatusCode { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? OriginalPath { get; set; }
    }
}

namespace LibraryManagementSystem.ViewModels
{
    public class BookEditViewModel : BookAddViewModel
    {
        public int Id { get; set; }
        public string? CurrentCoverImage { get; set; }
        public string? RowVersionBase64 { get; set; }
    }
}

namespace LibraryManagementSystem.ViewModels
{
    public class BookEditViewModel : BookAddViewModel
    {
        public int Id { get; set; }
        public string? CurrentCoverImage { get; set; }
    }
}

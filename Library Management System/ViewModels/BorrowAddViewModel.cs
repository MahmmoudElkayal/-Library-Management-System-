using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.ViewModels
{
    public class BorrowAddViewModel
    {
        [Display(Name = "Book")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a book")]
        public int BookId { get; set; }

        [Required(ErrorMessage = "Please select a member")]
        [Display(Name = "Member")]
        public string MemberId { get; set; } = string.Empty;

        public List<LookupItemViewModel>? Books { get; set; }
        public List<StringLookupItemViewModel>? Members { get; set; }
    }
}
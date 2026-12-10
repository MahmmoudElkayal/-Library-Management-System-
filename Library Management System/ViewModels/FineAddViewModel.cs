using System.ComponentModel.DataAnnotations;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LibraryManagementSystem.ViewModels
{
    public class FineAddViewModel
    {
        [Required(ErrorMessage = "Please select a member")]
        [Display(Name = "Member")]
        public string MemberId { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a borrow record")]
        [Display(Name = "Borrow Record")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a borrow record")]
        public int BorrowRecordId { get; set; }

        [Required(ErrorMessage = "Amount is required")]
        [Range(typeof(decimal), "0.01", "10000.00", ErrorMessage = "Amount must be between 0.01 and 10,000.00")]
        public decimal Amount { get; set; }

        [MaxLength(250, ErrorMessage = "Reason cannot exceed 250 characters")]
        [Display(Name = "Reason")]
        public string? Reason { get; set; }

        public List<LibraryMember>? Members { get; set; }
        public List<SelectListItem>? BorrowRecordOptions { get; set; }
    }
}

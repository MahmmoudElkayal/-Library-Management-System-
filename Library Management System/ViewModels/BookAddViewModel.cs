using System.ComponentModel.DataAnnotations;
using LibraryManagementSystem.Attributes;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Http;

namespace LibraryManagementSystem.ViewModels
{
    public class BookAddViewModel
    {
        [Required(ErrorMessage = "Title is required")]
        [MaxLength(200, ErrorMessage = "Title cannot exceed 200 characters")]
        public string Title { get; set; } = string.Empty;

        [MaxLength(20, ErrorMessage = "ISBN cannot exceed 20 characters")]
        public string? ISBN { get; set; }

        [MaxLength(2000, ErrorMessage = "Description cannot exceed 2000 characters")]
        [Display(Name = "Description")]
        public string? Description { get; set; }

        [Range(1400, 2100, ErrorMessage = "Please enter a valid publication year")]
        [Display(Name = "Published Year")]
        public int? PublishedYear { get; set; }

        [Range(1, 1000, ErrorMessage = "Total copies must be between 1 and 1,000")]
        [Display(Name = "Total Copies")]
        public int TotalCopies { get; set; } = 1;

        [Display(Name = "Cover Image")]
        [AllowedFileExtensions(ErrorMessage = "Only .jpg, .jpeg, .png, .gif files under 2MB are allowed.")]
        public IFormFile? CoverImage { get; set; }

        [Required(ErrorMessage = "Author is required")]
        [Display(Name = "Author")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select an author")]
        public int AuthorId { get; set; }

        [Required(ErrorMessage = "Category is required")]
        [Display(Name = "Category")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a category")]
        public int CategoryId { get; set; }

        public List<Author>? Authors { get; set; }
        public List<Category>? Categories { get; set; }
    }
}

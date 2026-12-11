using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LibraryManagementSystem.Models
{
    public class Book
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? ISBN { get; set; }

        [MaxLength(260)]
        public string? CoverImage { get; set; }

        [MaxLength(2000)]
        public string? Description { get; set; }

        public int? PublishedYear { get; set; }

        public int TotalCopies { get; set; } = 1;

        public int AvailableCopies { get; set; } = 1;

        public int AuthorId { get; set; }
        [ForeignKey("AuthorId")]
        public Author? Author { get; set; }

        public int CategoryId { get; set; }
        [ForeignKey("CategoryId")]
        public Category? Category { get; set; }

        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public bool IsArchived { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAtUtc { get; set; }

        public ICollection<BorrowRecord>? BorrowRecords { get; set; }

        public ICollection<BookReservation>? Reservations { get; set; }
    }
}

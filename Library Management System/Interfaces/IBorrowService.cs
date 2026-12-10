using LibraryManagementSystem.Services;

namespace LibraryManagementSystem.Interfaces
{
    public interface IBorrowService
    {
        Task<ServiceResult> RequestBookAsync(int bookId, string memberId);
        Task<ServiceResult> ApproveRequestAsync(int borrowRecordId, DateTime pickupDate);
        Task<ServiceResult> RejectRequestAsync(int borrowRecordId);
        Task<ServiceResult> CancelRequestAsync(int borrowRecordId, string memberId);
        Task<ServiceResult> CreateDirectBorrowAsync(int bookId, string memberId);
        Task<ServiceResult> ReturnBookAsync(int borrowRecordId);
    }
}

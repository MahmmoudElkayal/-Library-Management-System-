using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;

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
        Task<ServiceResult> RenewBorrowAsync(int borrowRecordId, string memberId);

        Task<BorrowFilterViewModel> GetBorrowsPageAsync(
            string? search,
            BorrowStatus? status,
            bool overdueOnly,
            int page,
            int pageSize);

        Task<PendingRequestsViewModel> GetPendingRequestsAsync();
        Task<MyBorrowsViewModel> GetMemberBorrowsAsync(string memberId);
        Task<BorrowRequestViewModel> GetRequestBookFormAsync(int? bookId = null);
        Task PopulateRequestBookFormAsync(BorrowRequestViewModel vm);
        Task<ServiceResult<BorrowApproveViewModel>> GetApproveFormAsync(int id);
        Task PopulateApproveFormDetailsAsync(BorrowApproveViewModel vm);
        Task<BorrowAddViewModel> GetDirectBorrowFormAsync();
        Task PopulateDirectBorrowFormAsync(BorrowAddViewModel vm);
    }
}

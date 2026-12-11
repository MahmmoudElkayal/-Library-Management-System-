using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IFineService
    {
        Task<FineFilterViewModel> GetFinesPageAsync(string? search, bool? isPaid, int page, int pageSize);
        Task<MyFinesViewModel> GetMemberFinesAsync(string memberId);
        Task<FineAddViewModel> GetCreateFormAsync();
        Task PopulateCreateFormAsync(FineAddViewModel vm);
        Task<ServiceResult> CreateFineAsync(FineAddViewModel vm);
        Task<ServiceResult> MarkPaidAsync(int id);
    }
}

using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LibraryManagementSystem.Interfaces
{
    public interface IFineService
    {
        Task<FineFilterViewModel> GetFinesPageAsync(string? search, bool? isPaid, int page, int pageSize);
        Task<MyFinesViewModel> GetMemberFinesAsync(string memberId);
        Task<FineAddViewModel> GetCreateFormAsync();
        Task<List<SelectListItem>> GetBorrowOptionsForMemberAsync(string memberId);
        Task PopulateCreateFormAsync(FineAddViewModel vm);
        Task<ServiceResult> CreateFineAsync(FineAddViewModel vm);
        Task<ServiceResult> MarkPaidAsync(int id);
    }
}

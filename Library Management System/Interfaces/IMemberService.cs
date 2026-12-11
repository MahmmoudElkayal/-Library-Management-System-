using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IMemberService
    {
        Task<MemberListViewModel> GetMembersPageAsync(string? search, int page, int pageSize);
        Task<MemberDetailsViewModel?> GetMemberDetailsAsync(string id);
        Task<ServiceResult> ToggleLockoutAsync(string targetUserId, string currentAdminId);
        Task<ServiceResult> ToggleAdminRoleAsync(string targetUserId, string currentAdminId);
    }
}

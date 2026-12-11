using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IMemberService
    {
        Task<MemberListViewModel> GetMembersPageAsync(string? search, int page, int pageSize);
        Task<MemberDetailsViewModel?> GetMemberDetailsAsync(string id);
    }
}

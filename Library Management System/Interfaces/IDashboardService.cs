using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IDashboardService
    {
        Task<DashboardViewModel> GetAdminDashboardAsync();
    }
}

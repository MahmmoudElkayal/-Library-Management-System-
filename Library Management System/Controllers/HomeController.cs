using System.Diagnostics;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    public class HomeController : Controller
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly IDashboardService dashboardService;

        public HomeController(IUnitOfWork unitOfWork, IDashboardService dashboardService)
        {
            this.unitOfWork = unitOfWork;
            this.dashboardService = dashboardService;
        }

        public async Task<IActionResult> Index(string? search, int? categoryId, int page = 1)
        {
            var vm = new BookCatalogViewModel
            {
                Search = search,
                CategoryId = categoryId,
                Books = await unitOfWork.Books.SearchPagedAsync(search, categoryId, null, false, page, 8),
                Categories = await unitOfWork.Categories.GetAllAsync()
            };
            return View(vm);
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Dashboard()
        {
            var vm = await dashboardService.GetAdminDashboardAsync();
            return View(vm);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}

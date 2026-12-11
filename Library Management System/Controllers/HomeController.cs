using System.Diagnostics;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    public class HomeController : Controller
    {
        private readonly IBookService bookService;
        private readonly IDashboardService dashboardService;

        public HomeController(IBookService bookService, IDashboardService dashboardService)
        {
            this.bookService = bookService;
            this.dashboardService = dashboardService;
        }

        public async Task<IActionResult> Index(string? search, int? categoryId, int page = 1)
        {
            var vm = await bookService.GetCatalogAsync(search, categoryId, null, false, page, 8);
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
        [ActionName("StatusCode")]
        public IActionResult StatusCodePage(int code)
        {
            var feature = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();

            var (title, message) = code switch
            {
                404 => ("Page Not Found", "The requested page or resource could not be found."),
                403 => ("Access Denied", "You do not have permission to view this resource."),
                500 => ("Server Error", "An unexpected error occurred while processing your request."),
                _ => ($"HTTP {code}", "An unexpected status code occurred.")
            };

            var vm = new StatusCodeViewModel
            {
                StatusCode = code,
                Title = title,
                Message = message,
                OriginalPath = feature?.OriginalPath
            };

            if (code >= 400 && code <= 599)
            {
                Response.StatusCode = code;
            }

            return View("StatusCode", vm);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}

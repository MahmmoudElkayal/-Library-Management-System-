using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LibraryManagementSystem.Services
{
    public class FineService : IFineService
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly UserManager<LibraryMember> userManager;
        private readonly ILogger<FineService> logger;

        public FineService(
            IUnitOfWork unitOfWork,
            UserManager<LibraryMember> userManager,
            ILogger<FineService> logger)
        {
            this.unitOfWork = unitOfWork;
            this.userManager = userManager;
            this.logger = logger;
        }

        public async Task<FineFilterViewModel> GetFinesPageAsync(
            string? search,
            bool? isPaid,
            int page,
            int pageSize)
        {
            var (_, totalUnpaid) = await unitOfWork.Fines.GetUnpaidStatsAsync();
            var pagedFines = await unitOfWork.Fines.SearchPagedAsync(search, isPaid, page, pageSize);

            return new FineFilterViewModel
            {
                Search = search,
                IsPaid = isPaid,
                TotalUnpaidAmount = totalUnpaid,
                Fines = new PagedResult<FineListItemViewModel>
                {
                    Page = pagedFines.Page,
                    PageSize = pagedFines.PageSize,
                    TotalCount = pagedFines.TotalCount,
                    Items = pagedFines.Items.Select(MapFineListItem).ToList()
                }
            };
        }

        public async Task<MyFinesViewModel> GetMemberFinesAsync(string memberId)
        {
            var fines = await unitOfWork.Fines.GetByMemberIdAsync(memberId);
            var items = fines.Select(MapFineListItem).ToList();

            return new MyFinesViewModel
            {
                Fines = items,
                TotalUnpaidAmount = items.Where(f => !f.IsPaid).Sum(f => f.Amount),
                TotalPaidAmount = items.Where(f => f.IsPaid).Sum(f => f.Amount)
            };
        }

        public async Task<FineAddViewModel> GetCreateFormAsync()
        {
            var vm = new FineAddViewModel();
            await PopulateCreateFormAsync(vm);
            return vm;
        }

        public async Task PopulateCreateFormAsync(FineAddViewModel vm)
        {
            vm.Members = await userManager.Users
                .AsNoTracking()
                .OrderBy(u => u.UserName)
                .Select(u => new StringLookupItemViewModel
                {
                    Id = u.Id,
                    Name = u.UserName ?? u.Email ?? u.Id
                })
                .ToListAsync();

            vm.BorrowRecordOptions = string.IsNullOrWhiteSpace(vm.MemberId)
                ? new List<SelectListItem>()
                : await GetBorrowOptionsForMemberAsync(vm.MemberId);
        }

        public async Task<List<SelectListItem>> GetBorrowOptionsForMemberAsync(string memberId)
        {
            if (string.IsNullOrWhiteSpace(memberId))
            {
                return new List<SelectListItem>();
            }

            var borrows = await unitOfWork.Borrows.GetByMemberIdAsync(memberId);

            return borrows
                .Select(br => new SelectListItem
                {
                    Value = br.Id.ToString(),
                    Text = $"#{br.Id} - {br.Book?.Title ?? "Unknown Book"} ({br.Status})"
                })
                .ToList();
        }

        public async Task<ServiceResult> CreateFineAsync(FineAddViewModel vm)
        {
            try
            {
                var borrowRecord = await unitOfWork.Borrows.GetByIdAsync(vm.BorrowRecordId);
                if (borrowRecord == null)
                {
                    return ServiceResult.Fail(
                        "Selected borrow record was not found.",
                        nameof(vm.BorrowRecordId));
                }

                if (!string.Equals(borrowRecord.MemberId, vm.MemberId, StringComparison.Ordinal))
                {
                    return ServiceResult.Fail(
                        "Selected borrow record does not belong to the chosen member.",
                        nameof(vm.BorrowRecordId));
                }

                var fine = new Fine
                {
                    Amount = vm.Amount,
                    IsPaid = false,
                    CreatedDate = DateTime.UtcNow,
                    Reason = string.IsNullOrWhiteSpace(vm.Reason) ? "Manual fine" : vm.Reason.Trim(),
                    BorrowRecordId = vm.BorrowRecordId,
                    MemberId = vm.MemberId
                };

                await unitOfWork.Fines.AddAsync(fine);
                await unitOfWork.SaveChangesAsync();

                logger.LogInformation(
                    "Fine created for member {MemberId} and borrow record {BorrowRecordId}.",
                    vm.MemberId,
                    vm.BorrowRecordId);

                return ServiceResult.Ok("Fine created successfully.");
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Failed to create fine for member {MemberId} and borrow record {BorrowRecordId}.",
                    vm.MemberId,
                    vm.BorrowRecordId);
                return ServiceResult.Fail("An error occurred while creating the fine. Please try again.");
            }
        }

        public async Task<ServiceResult> MarkPaidAsync(int id)
        {
            var fine = await unitOfWork.Fines.GetByIdAsync(id);
            if (fine == null)
            {
                return ServiceResult.NotFound("Fine not found.");
            }

            if (fine.IsPaid)
            {
                return ServiceResult.Fail("This fine is already marked as paid.");
            }

            try
            {
                fine.IsPaid = true;
                fine.PaidDate = DateTime.UtcNow;
                unitOfWork.Fines.Update(fine);
                await unitOfWork.SaveChangesAsync();

                logger.LogInformation("Fine {FineId} marked as paid.", id);
                return ServiceResult.Ok("Fine marked as paid.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to mark fine {FineId} as paid.", id);
                return ServiceResult.Fail("An error occurred while marking the fine as paid. Please try again.");
            }
        }

        private static FineListItemViewModel MapFineListItem(Fine f) =>
            new()
            {
                Id = f.Id,
                BorrowRecordId = f.BorrowRecordId,
                BookTitle = f.BorrowRecord?.Book?.Title,
                MemberId = f.MemberId,
                MemberName = f.Member?.UserName ?? string.Empty,
                Amount = f.Amount,
                IsPaid = f.IsPaid,
                CreatedDate = f.CreatedDate,
                PaidDate = f.PaidDate,
                Reason = f.Reason
            };
    }
}

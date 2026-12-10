using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class MemberController : Controller
    {
        private readonly UserManager<LibraryMember> userManager;
        private readonly SignInManager<LibraryMember> signInManager;
        private readonly IFileStorageService fileStorage;
        private readonly ILogger<MemberController> logger;

        public MemberController(
            UserManager<LibraryMember> userManager,
            SignInManager<LibraryMember> signInManager,
            IFileStorageService fileStorage,
            ILogger<MemberController> logger)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
            this.fileStorage = fileStorage;
            this.logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var user = await userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var vm = new EditProfileViewModel
            {
                UserName = user.UserName ?? "",
                Email = user.Email,
                Address = user.Address,
                CurrentProfileImage = user.ProfileImage
            };
            return View("Profile", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(EditProfileViewModel vm)
        {
            var user = await userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var oldImage = user.ProfileImage;

            if (ModelState.IsValid)
            {
                if (!string.Equals(user.UserName, vm.UserName, StringComparison.OrdinalIgnoreCase))
                {
                    var setUserName = await userManager.SetUserNameAsync(user, vm.UserName);
                    if (!setUserName.Succeeded)
                    {
                        foreach (var e in setUserName.Errors) ModelState.AddModelError("", e.Description);
                        vm.CurrentProfileImage = oldImage;
                        return View("Profile", vm);
                    }
                }

                if (!string.IsNullOrWhiteSpace(vm.Email) && !string.Equals(user.Email, vm.Email, StringComparison.OrdinalIgnoreCase))
                {
                    var setEmail = await userManager.SetEmailAsync(user, vm.Email);
                    if (!setEmail.Succeeded)
                    {
                        foreach (var e in setEmail.Errors) ModelState.AddModelError("", e.Description);
                        vm.CurrentProfileImage = oldImage;
                        return View("Profile", vm);
                    }
                }

                user.Address = vm.Address;
                string? newImage = null;

                try
                {
                    if (vm.ProfileImage != null && vm.ProfileImage.Length > 0)
                    {
                        newImage = await fileStorage.SaveImageAsync(vm.ProfileImage, "members");
                        user.ProfileImage = newImage;
                    }

                    var updateResult = await userManager.UpdateAsync(user);
                    if (!updateResult.Succeeded)
                    {
                        fileStorage.DeleteImage(newImage, "members");
                        foreach (var e in updateResult.Errors) ModelState.AddModelError("", e.Description);
                        vm.CurrentProfileImage = oldImage;
                        return View("Profile", vm);
                    }

                    if (newImage != null && !string.IsNullOrEmpty(oldImage))
                    {
                        fileStorage.DeleteImage(oldImage, "members");
                    }

                    await signInManager.RefreshSignInAsync(user);
                    TempData["Success"] = "Profile updated successfully.";
                    return RedirectToAction(nameof(Profile));
                }
                catch (InvalidOperationException ex)
                {
                    fileStorage.DeleteImage(newImage, "members");
                    ModelState.AddModelError("", ex.Message);
                }
                catch (Exception ex)
                {
                    fileStorage.DeleteImage(newImage, "members");
                    logger.LogError(ex, "Failed to update profile for user {UserId}.", user.Id);
                    ModelState.AddModelError("", "An error occurred while updating your profile. Please try again.");
                }
            }

            vm.CurrentProfileImage = oldImage;
            return View("Profile", vm);
        }
    }
}

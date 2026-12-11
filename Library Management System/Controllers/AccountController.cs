using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LibraryManagementSystem.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<LibraryMember> userManager;
        private readonly SignInManager<LibraryMember> signInManager;
        private readonly IFileStorageService fileStorage;
        private readonly ILogger<AccountController> logger;

        public AccountController(
            UserManager<LibraryMember> userManager,
            SignInManager<LibraryMember> signInManager,
            IFileStorageService fileStorage,
            ILogger<AccountController> logger)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
            this.fileStorage = fileStorage;
            this.logger = logger;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AuthPolicy")]
        public async Task<IActionResult> Login(LoginViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var identifier = (vm.Identifier ?? "").Trim();
                LibraryMember? user = await userManager.FindByNameAsync(identifier);
                if (user == null && identifier.Contains('@'))
                {
                    user = await userManager.FindByEmailAsync(identifier);
                }

                if (user != null)
                {
                    var result = await signInManager.PasswordSignInAsync(
                        user, vm.Password, vm.RememberMe, lockoutOnFailure: true);

                    if (result.Succeeded)
                    {
                        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
                        {
                            return Redirect(vm.ReturnUrl);
                        }

                        if (await userManager.IsInRoleAsync(user, "Admin"))
                        {
                            return RedirectToAction("Dashboard", "Home");
                        }

                        return RedirectToAction("Index", "Home");
                    }

                    if (result.IsLockedOut)
                    {
                        logger.LogWarning("Locked out user {UserName} attempted to log in.", user.UserName);
                        ModelState.AddModelError("", "Your account is temporarily locked due to multiple failed login attempts. Please try again later.");
                        return View(vm);
                    }
                }

                ModelState.AddModelError("", "Invalid username/password.");
            }

            return View(vm);
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View(new RegisterUserViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AuthPolicy")]
        public async Task<IActionResult> Register(RegisterUserViewModel vm)
        {
            if (ModelState.IsValid)
            {
                string? savedImage = null;
                try
                {
                    var appUser = new LibraryMember
                    {
                        UserName = vm.UserName,
                        Email = vm.Email,
                        Address = vm.Address
                    };

                    if (vm.ProfileImage != null && vm.ProfileImage.Length > 0)
                    {
                        savedImage = await fileStorage.SaveImageAsync(vm.ProfileImage, "members");
                        appUser.ProfileImage = savedImage;
                    }

                    IdentityResult result = await userManager.CreateAsync(appUser, vm.Password);
                    if (result.Succeeded)
                    {
                        var roleResult = await userManager.AddToRoleAsync(appUser, "Member");
                        if (!roleResult.Succeeded)
                        {
                            logger.LogError(
                                "Failed to assign the Member role to {UserName}: {Errors}",
                                vm.UserName,
                                string.Join("; ", roleResult.Errors.Select(e => e.Description)));

                            await userManager.DeleteAsync(appUser);
                            fileStorage.DeleteImage(savedImage, "members");

                            ModelState.AddModelError("", "An error occurred while creating your account. Please try again.");
                            return View("Register", vm);
                        }

                        await signInManager.SignInAsync(appUser, isPersistent: false);
                        return RedirectToAction("Index", "Home");
                    }

                    fileStorage.DeleteImage(savedImage, "members");
                    foreach (var error in result.Errors)
                    {
                        ModelState.AddModelError("", error.Description);
                    }
                }
                catch (InvalidOperationException ex)
                {
                    fileStorage.DeleteImage(savedImage, "members");
                    ModelState.AddModelError("", ex.Message);
                }
                catch (Exception ex)
                {
                    fileStorage.DeleteImage(savedImage, "members");
                    logger.LogError(ex, "An unexpected error occurred during user registration for {UserName}.", vm.UserName);
                    ModelState.AddModelError("", "An error occurred while creating your account. Please try again.");
                }
            }

            return View("Register", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View("AccessDenied");
        }
    }
}

using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Models;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;

    public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, ApplicationDbContext context)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _context = context;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản đang bị khoá. Vui lòng thử lại sau hoặc liên hệ quản trị viên.");
            return View(model);
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng.");
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        await StartSessionAsync(user!);
        TempData["Success"] = $"Chào mừng {user!.DisplayName} quay lại!";
        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new RegisterViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
            DisplayName = model.DisplayName.Trim(),
            JoinedOn = DateTime.Now
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var description in result.Errors.Select(e => e.Description).Distinct())
            {
                ModelState.AddModelError(string.Empty, description);
            }

            return View(model);
        }

        // Tài khoản tự đăng ký luôn là Thành viên; Admin có thể nâng quyền sau.
        await _userManager.AddToRoleAsync(user, AppRoles.Member);
        await _signInManager.SignInAsync(user, isPersistent: false);
        await StartSessionAsync(user);
        TempData["Success"] = "Đăng ký thành công! Hãy tải lên bài hát đầu tiên hoặc tạo playlist của bạn.";
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        HttpContext.Session.Clear();
        TempData["Success"] = "Bạn đã đăng xuất.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile() => View(await BuildProfileAsync());

    /// <summary>Cập nhật tên hiển thị và giới thiệu.</summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Profile([Bind(Prefix = "Profile")] ProfileViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            var page = await BuildProfileAsync();
            page.Profile.DisplayName = model.DisplayName;
            page.Profile.Bio = model.Bio;
            return View(page);
        }

        user.DisplayName = model.DisplayName.Trim();
        user.Bio = string.IsNullOrWhiteSpace(model.Bio) ? null : model.Bio.Trim();
        await _userManager.UpdateAsync(user);
        HttpContext.Session.SetString(SessionKeys.DisplayName, user.DisplayName);
        TempData["Success"] = "Đã cập nhật hồ sơ.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "Password")] ChangePasswordViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (ModelState.IsValid)
        {
            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (result.Succeeded)
            {
                // Làm mới cookie đăng nhập (security stamp đã đổi).
                await _signInManager.RefreshSignInAsync(user);
                TempData["Success"] = "Đổi mật khẩu thành công.";
                return RedirectToAction(nameof(Profile));
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }

        var page = await BuildProfileAsync();
        ViewBag.ActiveTab = "password";
        return View(nameof(Profile), page);
    }

    private async Task<ProfilePageViewModel> BuildProfileAsync()
    {
        var user = (await _userManager.GetUserAsync(User))!;
        var roles = await _userManager.GetRolesAsync(user);
        return new ProfilePageViewModel
        {
            Profile = new ProfileViewModel
            {
                DisplayName = user.DisplayName,
                Bio = user.Bio,
                Email = user.Email ?? string.Empty,
                Role = AppRoles.DisplayName(roles.FirstOrDefault()),
                JoinedOn = user.JoinedOn
            },
            SongCount = await _context.Songs.CountAsync(s => s.UploaderId == user.Id),
            PlaylistCount = await _context.Playlists.CountAsync(p => p.OwnerId == user.Id),
            FavoriteCount = await _context.Favorites.CountAsync(f => f.UserId == user.Id),
            TotalPlays = await _context.Songs.Where(s => s.UploaderId == user.Id).SumAsync(s => s.PlayCount)
        };
    }

    /// <summary>Lưu một vài thông tin hiển thị vào Session sau khi đăng nhập.</summary>
    private async Task StartSessionAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        HttpContext.Session.SetString(SessionKeys.DisplayName, user.DisplayName);
        HttpContext.Session.SetString(SessionKeys.RoleName, AppRoles.DisplayName(roles.FirstOrDefault()));
        HttpContext.Session.SetString(SessionKeys.LoginAt, DateTime.Now.ToString("HH:mm dd/MM/yyyy"));
    }

    /// <summary>Chỉ chuyển hướng tới URL nội bộ (chống tấn công Open Redirect).</summary>
    private IActionResult RedirectToLocal(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
}

/// <summary>Tên khoá Session dùng chung.</summary>
public static class SessionKeys
{
    public const string DisplayName = "DisplayName";
    public const string RoleName = "RoleName";
    public const string LoginAt = "LoginAt";
    public const string RecentSearches = "RecentSearches";
    public const string PlayedPrefix = "Played:";
}

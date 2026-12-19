using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Models;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

/// <summary>Quản lý tài khoản và phân quyền. Chỉ Quản trị viên.</summary>
[Authorize(Roles = AppRoles.Admin)]
public class UsersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public UsersController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? keyword, string? role)
    {
        ViewBag.Keyword = keyword;
        ViewBag.Role = role;
        return View(await RowsAsync(keyword, role));
    }

    /// <summary>AJAX: lọc tài khoản theo từ khoá / vai trò, trả Partial View.</summary>
    [HttpGet]
    public async Task<IActionResult> Search(string? keyword, string? role) =>
        PartialView("_UserTable", await RowsAsync(keyword, role));

    /// <summary>AJAX: đổi vai trò. Không cho tự đổi vai trò của chính mình.</summary>
    [HttpPost]
    public async Task<IActionResult> ChangeRole(string id, string role)
    {
        if (!AppRoles.All.Contains(role))
        {
            return BadRequest(new { ok = false, message = "Vai trò không hợp lệ." });
        }

        if (id == User.UserId())
        {
            return BadRequest(new { ok = false, message = "Không thể tự thay đổi vai trò của chính mình." });
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound(new { ok = false, message = "Không tìm thấy tài khoản." });
        }

        await _userManager.RemoveFromRolesAsync(user, await _userManager.GetRolesAsync(user));
        await _userManager.AddToRoleAsync(user, role);
        // Đổi security stamp => trong vòng 1 phút cookie cũ của người đó bị từ chối (bị đăng xuất),
        // đăng nhập lại sẽ nhận quyền mới. Tránh việc người bị hạ quyền vẫn giữ quyền cũ.
        await _userManager.UpdateSecurityStampAsync(user);
        return Json(new { ok = true, message = $"Đã chuyển {user.DisplayName} sang vai trò {AppRoles.DisplayName(role)}." });
    }

    /// <summary>AJAX: khoá / mở khoá tài khoản.</summary>
    [HttpPost]
    public async Task<IActionResult> ToggleLock(string id)
    {
        if (id == User.UserId())
        {
            return BadRequest(new { ok = false, message = "Không thể tự khoá tài khoản của chính mình." });
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound(new { ok = false, message = "Không tìm thấy tài khoản." });
        }

        var locked = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.Now;
        await _userManager.SetLockoutEnabledAsync(user, true);
        await _userManager.SetLockoutEndDateAsync(user, locked ? null : DateTimeOffset.MaxValue);
        await _userManager.UpdateSecurityStampAsync(user);
        return Json(new
        {
            ok = true,
            locked = !locked,
            message = locked ? $"Đã mở khoá tài khoản {user.DisplayName}." : $"Đã khoá tài khoản {user.DisplayName}."
        });
    }

    private async Task<List<UserRowViewModel>> RowsAsync(string? keyword, string? role)
    {
        var roleNames = await (from ur in _context.UserRoles
                               join r in _context.Roles on ur.RoleId equals r.Id
                               select new { ur.UserId, r.Name }).ToListAsync();
        var roleOf = roleNames.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.First().Name ?? string.Empty);

        var query = _context.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(u => u.DisplayName.Contains(k) || u.Email!.Contains(k));
        }

        var now = DateTimeOffset.Now;
        var users = await query
            .OrderBy(u => u.JoinedOn)
            .Select(u => new UserRowViewModel
            {
                Id = u.Id,
                DisplayName = u.DisplayName,
                Email = u.Email ?? string.Empty,
                IsLocked = u.LockoutEnd != null && u.LockoutEnd > now,
                JoinedOn = u.JoinedOn,
                SongCount = u.Songs.Count,
                PlaylistCount = u.Playlists.Count
            })
            .ToListAsync();

        foreach (var user in users)
        {
            user.Role = roleOf.GetValueOrDefault(user.Id, string.Empty);
        }

        return string.IsNullOrEmpty(role) ? users : users.Where(u => u.Role == role).ToList();
    }
}

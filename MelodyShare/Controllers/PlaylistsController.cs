using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Models;
using MelodyShare.Services;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

public class PlaylistsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IPlaylistService _playlists;
    private readonly IMusicService _music;
    private readonly ICacheService _cache;

    public PlaylistsController(ApplicationDbContext context, IPlaylistService playlists, IMusicService music, ICacheService cache)
    {
        _context = context;
        _playlists = playlists;
        _music = music;
        _cache = cache;
    }

    /// <summary>Playlist của tôi.</summary>
    [Authorize]
    public async Task<IActionResult> Index()
    {
        var userId = User.UserId()!;
        var items = await _context.Playlists.AsNoTracking()
            .Where(p => p.OwnerId == userId)
            .OrderByDescending(p => p.UpdatedAt)
            .Select(Projections.PlaylistCard)
            .ToListAsync();
        return View(items);
    }

    /// <summary>Khám phá playlist công khai của mọi người (lọc bằng AJAX).</summary>
    public async Task<IActionResult> Discover(string? keyword)
    {
        ViewBag.Keyword = keyword;
        return View(await PublicPlaylistsAsync(keyword));
    }

    [HttpGet]
    public async Task<IActionResult> DiscoverSearch(string? keyword) =>
        PartialView("_PlaylistGrid", await PublicPlaylistsAsync(keyword));

    public async Task<IActionResult> Details(int id)
    {
        var playlist = await _context.Playlists.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (playlist is null)
        {
            return NotFound();
        }

        var isOwner = playlist.OwnerId == User.UserId();
        if (!playlist.IsPublic && !isOwner && !User.IsStaff())
        {
            // Playlist riêng tư chỉ mở được bằng link chia sẻ /p/{mã}.
            return NotFound();
        }

        return View("Details", await BuildDetailsAsync(playlist, viaShareLink: false));
    }

    /// <summary>Link chia sẻ /p/{code}: mở được cả playlist riêng tư (giống "chỉ người có link").</summary>
    [HttpGet]
    public async Task<IActionResult> Shared(string code)
    {
        if (!ShareCode.LooksValid(code))
        {
            return NotFound();
        }

        var playlist = await _context.Playlists.AsNoTracking().FirstOrDefaultAsync(p => p.ShareCode == code);
        return playlist is null ? NotFound() : View("Details", await BuildDetailsAsync(playlist, viaShareLink: true));
    }

    // ===================== Tạo / sửa / xoá =====================

    [Authorize]
    [HttpGet]
    public IActionResult Create() => View(new PlaylistFormViewModel());

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Create(PlaylistFormViewModel model, int? addSongId)
    {
        var userId = User.UserId()!;
        await ValidateNameAsync(model, userId);
        if (!ModelState.IsValid)
        {
            return IsAjax() ? BadRequest(new { ok = false, message = FirstError() }) : View(model);
        }

        var playlist = new Playlist
        {
            Name = model.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            IsPublic = model.IsPublic,
            OwnerId = userId,
            ShareCode = await _playlists.NewShareCodeAsync(),
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };
        _context.Playlists.Add(playlist);
        await _context.SaveChangesAsync();
        _cache.Remove(CacheKeys.HomePlaylists);

        // Tạo nhanh từ hộp thoại "Thêm vào playlist" ở trang bài hát (AJAX).
        if (IsAjax())
        {
            var message = $"Đã tạo playlist \"{playlist.Name}\".";
            if (addSongId.HasValue)
            {
                var added = await _playlists.AddSongAsync(playlist.Id, addSongId.Value, userId);
                message = added.Message;
            }

            return Json(new { ok = true, id = playlist.Id, name = playlist.Name, message });
        }

        TempData["Success"] = $"Đã tạo playlist \"{playlist.Name}\". Hãy thêm bài hát từ trang Khám phá.";
        return RedirectToAction(nameof(Details), new { id = playlist.Id });
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var playlist = await _context.Playlists.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (playlist is null)
        {
            return NotFound();
        }

        if (playlist.OwnerId != User.UserId())
        {
            return Forbid();
        }

        return View(new PlaylistFormViewModel { Id = playlist.Id, Name = playlist.Name, Description = playlist.Description, IsPublic = playlist.IsPublic });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Edit(int id, PlaylistFormViewModel model)
    {
        var playlist = await _context.Playlists.FirstOrDefaultAsync(p => p.Id == id);
        if (playlist is null)
        {
            return NotFound();
        }

        if (playlist.OwnerId != User.UserId())
        {
            return Forbid();
        }

        model.Id = id;
        await ValidateNameAsync(model, playlist.OwnerId);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        playlist.Name = model.Name.Trim();
        playlist.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        playlist.IsPublic = model.IsPublic;
        playlist.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();
        _cache.Remove(CacheKeys.HomePlaylists);

        TempData["Success"] = "Đã cập nhật playlist.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var playlist = await _context.Playlists.FirstOrDefaultAsync(p => p.Id == id);
        if (playlist is null)
        {
            return NotFound();
        }

        if (playlist.OwnerId != User.UserId() && !User.IsInRole(AppRoles.Admin))
        {
            return Forbid();
        }

        _context.Playlists.Remove(playlist);
        await _context.SaveChangesAsync();
        _cache.Remove(CacheKeys.HomePlaylists);
        TempData["Success"] = $"Đã xoá playlist \"{playlist.Name}\".";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>AJAX: tạo link chia sẻ mới (link cũ hết hiệu lực).</summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> ResetShareLink(int id)
    {
        var playlist = await _context.Playlists.FirstOrDefaultAsync(p => p.Id == id);
        if (playlist is null)
        {
            return NotFound(new { ok = false });
        }

        if (playlist.OwnerId != User.UserId())
        {
            return StatusCode(403, new { ok = false, message = "Bạn không có quyền với playlist này." });
        }

        playlist.ShareCode = await _playlists.NewShareCodeAsync();
        await _context.SaveChangesAsync();
        return Json(new { ok = true, url = $"{Request.Scheme}://{Request.Host}/p/{playlist.ShareCode}", message = "Đã tạo link mới, link cũ không còn dùng được." });
    }

    // ===================== Quản lý bài hát trong playlist (AJAX) =====================

    /// <summary>AJAX: danh sách playlist của tôi, đánh dấu playlist nào đã có bài hát.</summary>
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Mine(int songId)
    {
        var userId = User.UserId()!;
        var items = await _context.Playlists.AsNoTracking()
            .Where(p => p.OwnerId == userId)
            .OrderByDescending(p => p.UpdatedAt)
            .Select(p => new { id = p.Id, name = p.Name, count = p.Items.Count, has = p.Items.Any(i => i.SongId == songId) })
            .ToListAsync();
        return Json(items);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> AddSong(int playlistId, int songId) =>
        ToJson(await _playlists.AddSongAsync(playlistId, songId, User.UserId()!));

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> RemoveSong(int playlistId, int songId) =>
        ToJson(await _playlists.RemoveSongAsync(playlistId, songId, User.UserId()!));

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Move(int playlistId, int songId, int direction) =>
        ToJson(await _playlists.MoveAsync(playlistId, songId, direction, User.UserId()!));

    // ===================== Hàm dùng chung =====================

    private IActionResult ToJson(OpResult result) => result.Status switch
    {
        OpStatus.Ok => Json(new { ok = true, message = result.Message }),
        OpStatus.NotFound => NotFound(new { ok = false, message = result.Message }),
        OpStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { ok = false, message = result.Message }),
        _ => BadRequest(new { ok = false, message = result.Message })
    };

    private async Task<PlaylistDetailsViewModel> BuildDetailsAsync(Playlist playlist, bool viaShareLink)
    {
        var userId = User.UserId();
        var isOwner = playlist.OwnerId == userId;
        var info = await _context.Playlists.AsNoTracking().Where(p => p.Id == playlist.Id).Select(Projections.PlaylistCard).FirstAsync();

        // Chỉ hiện bài còn nghe được: công khai đã duyệt, hoặc bài của chính người xem.
        var all = await _context.PlaylistSongs.AsNoTracking()
            .Where(i => i.PlaylistId == playlist.Id)
            .OrderBy(i => i.Position)
            .Select(i => i.Song!)
            .Select(Projections.SongCard)
            .ToListAsync();
        var visible = all.Where(s => SongAccess.CanListen(s.Status, s.Visibility, s.UploaderId, userId, User.IsStaff())).ToList();
        await _music.MarkFavoritesAsync(visible, userId);

        ViewBag.ShareUrl = $"{Request.Scheme}://{Request.Host}/p/{playlist.ShareCode}";
        return new PlaylistDetailsViewModel
        {
            Info = info,
            IsOwner = isOwner,
            ViaShareLink = viaShareLink,
            Songs = visible,
            HiddenCount = all.Count - visible.Count
        };
    }

    private async Task<List<PlaylistCardViewModel>> PublicPlaylistsAsync(string? keyword)
    {
        var query = _context.Playlists.AsNoTracking().Where(p => p.IsPublic && p.Items.Any());
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(p => p.Name.Contains(k) || (p.Description != null && p.Description.Contains(k)) || p.Owner!.DisplayName.Contains(k));
        }

        return await query.OrderByDescending(p => p.UpdatedAt).Take(48).Select(Projections.PlaylistCard).ToListAsync();
    }

    private async Task ValidateNameAsync(PlaylistFormViewModel model, string ownerId)
    {
        if (!string.IsNullOrWhiteSpace(model.Name)
            && await _context.Playlists.AnyAsync(p => p.OwnerId == ownerId && p.Name == model.Name.Trim() && p.Id != model.Id))
        {
            ModelState.AddModelError(nameof(model.Name), "Bạn đã có playlist cùng tên.");
        }
    }

    private bool IsAjax() => Request.Headers.XRequestedWith == "XMLHttpRequest";

    private string FirstError() =>
        ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Dữ liệu không hợp lệ.";
}

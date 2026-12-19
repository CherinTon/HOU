using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Models;
using MelodyShare.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

[Authorize]
public class FavoritesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IMusicService _music;

    public FavoritesController(ApplicationDbContext context, IMusicService music)
    {
        _context = context;
        _music = music;
    }

    /// <summary>Danh sách bài hát yêu thích (chỉ những bài vẫn còn nghe được).</summary>
    public async Task<IActionResult> Index()
    {
        var userId = User.UserId()!;
        var songs = await _context.Favorites.AsNoTracking()
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.CreatedAt)
            .Select(f => f.Song!)
            .Where(s => s.UploaderId == userId || (s.Status == SongStatus.Approved && s.Visibility == SongVisibility.Public))
            .Select(Projections.SongCard)
            .ToListAsync();
        foreach (var song in songs)
        {
            song.IsFavorite = true;
        }

        return View(songs);
    }

    /// <summary>AJAX: bật / tắt yêu thích, trả JSON để cập nhật icon trái tim và số đếm.</summary>
    [HttpPost]
    public async Task<IActionResult> Toggle(int songId)
    {
        var result = await _music.ToggleFavoriteAsync(User.UserId()!, songId);
        if (!result.Succeeded)
        {
            return BadRequest(new { ok = false, message = result.Error });
        }

        return Json(new
        {
            ok = true,
            isFavorite = result.IsFavorite,
            count = result.Count,
            message = result.IsFavorite ? "Đã thêm vào Yêu thích." : "Đã bỏ khỏi Yêu thích."
        });
    }
}

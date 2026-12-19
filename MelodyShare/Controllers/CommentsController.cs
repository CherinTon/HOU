using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Models;
using MelodyShare.Services;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

/// <summary>Bình luận dưới bài hát. Toàn bộ thao tác dùng AJAX + Partial View.</summary>
public class CommentsController : Controller
{
    private const int MaxLength = 500;

    private readonly ApplicationDbContext _context;

    public CommentsController(ApplicationDbContext context)
    {
        _context = context;
    }

    /// <summary>AJAX: danh sách bình luận (Partial View). Kiểm duyệt viên thấy cả bình luận đã ẩn.</summary>
    [HttpGet]
    public async Task<IActionResult> List(int songId, string? t)
    {
        var song = await FindListenableAsync(songId, t);
        if (song is null)
        {
            return NotFound();
        }

        return PartialView("_CommentList", await BuildListAsync(songId));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Create(int songId, string? content, string? t)
    {
        var text = content?.Trim() ?? string.Empty;
        if (text.Length is 0 or > MaxLength)
        {
            return BadRequest(new { ok = false, message = $"Bình luận phải từ 1 đến {MaxLength} ký tự." });
        }

        if (await FindListenableAsync(songId, t) is null)
        {
            return NotFound(new { ok = false, message = "Không tìm thấy bài hát." });
        }

        // Lưu nguyên văn; khi hiển thị Razor tự encode HTML nên chuỗi <script> không chạy được (chống XSS).
        _context.Comments.Add(new Comment { SongId = songId, UserId = User.UserId()!, Content = text, CreatedAt = DateTime.Now });
        await _context.SaveChangesAsync();
        return PartialView("_CommentList", await BuildListAsync(songId));
    }

    /// <summary>AJAX: ẩn / hiện bình luận (kiểm duyệt viên) hoặc xoá bình luận của chính mình.</summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Moderate(int id, string op)
    {
        var comment = await _context.Comments.FirstOrDefaultAsync(c => c.Id == id);
        if (comment is null)
        {
            return NotFound(new { ok = false });
        }

        var isStaff = User.IsStaff();
        switch (op)
        {
            case "toggle" when isStaff:
                comment.IsHidden = !comment.IsHidden;
                break;
            case "delete" when isStaff || comment.UserId == User.UserId():
                _context.Comments.Remove(comment);
                break;
            default:
                return StatusCode(StatusCodes.Status403Forbidden, new { ok = false, message = "Bạn không có quyền." });
        }

        await _context.SaveChangesAsync();
        return PartialView("_CommentList", await BuildListAsync(comment.SongId));
    }

    private async Task<Song?> FindListenableAsync(int songId, string? token)
    {
        var song = await _context.Songs.AsNoTracking().FirstOrDefaultAsync(s => s.Id == songId);
        return song is not null && SongAccess.CanListen(song, User.UserId(), User.IsStaff(), token == song.ShareToken) ? song : null;
    }

    private async Task<CommentListViewModel> BuildListAsync(int songId)
    {
        var isStaff = User.IsStaff();
        var items = await _context.Comments.AsNoTracking()
            .Where(c => c.SongId == songId && (isStaff || !c.IsHidden))
            .OrderByDescending(c => c.CreatedAt)
            .Take(50)
            .Select(c => new CommentViewModel
            {
                Id = c.Id,
                UserId = c.UserId,
                UserName = c.User!.DisplayName,
                Content = c.Content,
                CreatedAt = c.CreatedAt,
                IsHidden = c.IsHidden
            })
            .ToListAsync();

        return new CommentListViewModel
        {
            SongId = songId,
            CanModerate = isStaff,
            IsAuthenticated = User.Identity?.IsAuthenticated == true,
            Items = items
        };
    }
}

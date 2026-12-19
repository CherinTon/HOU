using MelodyShare.Data;
using MelodyShare.Models;
using MelodyShare.Services;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

/// <summary>Quản lý thể loại nhạc (CRUD). Admin và Moderator.</summary>
[Authorize(Roles = AppRoles.Staff)]
public class GenresController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ICacheService _cache;

    public GenresController(ApplicationDbContext context, ICacheService cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<IActionResult> Index() => View(await RowsAsync());

    /// <summary>
    /// API công khai trả danh sách thể loại đang dùng (JSON).
    /// [ResponseCache] + Response Caching Middleware: phản hồi được cache 5 phút ở máy chủ và trình duyệt.
    /// </summary>
    [AllowAnonymous]
    [HttpGet]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Api() =>
        Json(await _context.Genres.AsNoTracking()
            .Where(g => g.IsActive)
            .OrderBy(g => g.Name)
            .Select(g => new { g.Id, g.Name, g.ColorHex, generatedAt = DateTime.Now.ToString("HH:mm:ss") })
            .ToListAsync());

    public IActionResult Create() => View(new Genre());

    [HttpPost]
    public async Task<IActionResult> Create([Bind("Name,Description,ColorHex,IsActive")] Genre genre)
    {
        await ValidateAsync(genre);
        if (!ModelState.IsValid)
        {
            return View(genre);
        }

        genre.Name = genre.Name.Trim();
        _context.Genres.Add(genre);
        await _context.SaveChangesAsync();
        _cache.InvalidateAll();
        TempData["Success"] = $"Đã thêm thể loại \"{genre.Name}\".";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var genre = await _context.Genres.FindAsync(id);
        return genre is null ? NotFound() : View(genre);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,ColorHex,IsActive")] Genre input)
    {
        var genre = await _context.Genres.FindAsync(id);
        if (genre is null)
        {
            return NotFound();
        }

        input.Id = id;
        await ValidateAsync(input);
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        genre.Name = input.Name.Trim();
        genre.Description = input.Description;
        genre.ColorHex = input.ColorHex;
        genre.IsActive = input.IsActive;
        await _context.SaveChangesAsync();
        _cache.InvalidateAll();
        TempData["Success"] = "Đã cập nhật thể loại.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var genre = await _context.Genres.FindAsync(id);
        if (genre is null)
        {
            return NotFound();
        }

        if (await _context.Songs.AnyAsync(s => s.GenreId == id))
        {
            TempData["Error"] = $"Thể loại \"{genre.Name}\" đang có bài hát nên không xoá được. Hãy tắt \"Đang sử dụng\" thay vì xoá.";
            return RedirectToAction(nameof(Index));
        }

        _context.Genres.Remove(genre);
        await _context.SaveChangesAsync();
        _cache.InvalidateAll();
        TempData["Success"] = $"Đã xoá thể loại \"{genre.Name}\".";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(Genre genre)
    {
        if (!string.IsNullOrWhiteSpace(genre.Name)
            && await _context.Genres.AnyAsync(g => g.Name == genre.Name.Trim() && g.Id != genre.Id))
        {
            ModelState.AddModelError(nameof(Genre.Name), "Tên thể loại đã tồn tại.");
        }
    }

    private Task<List<GenreRowViewModel>> RowsAsync() =>
        _context.Genres.AsNoTracking()
            .OrderBy(g => g.Name)
            .Select(g => new GenreRowViewModel
            {
                Id = g.Id,
                Name = g.Name,
                Description = g.Description,
                ColorHex = g.ColorHex,
                IsActive = g.IsActive,
                SongCount = g.Songs.Count,
                PlayCount = g.Songs.Sum(s => s.PlayCount)
            })
            .ToListAsync();
}

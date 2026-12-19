using System.Diagnostics;
using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Models;
using MelodyShare.Services;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

public class HomeController : Controller
{
    public const string ThemeCookie = "MelodyShare.Theme";

    private readonly ApplicationDbContext _context;
    private readonly IMusicService _music;
    private readonly ICacheService _cache;

    public HomeController(ApplicationDbContext context, IMusicService music, ICacheService cache)
    {
        _context = context;
        _music = music;
        _cache = cache;
    }

    /// <summary>
    /// Trang chủ. Các khối dữ liệu dùng chung cho mọi người (thịnh hành, mới nhất, playlist nổi bật, bộ đếm)
    /// được cache 60 giây bằng IMemoryCache; phần riêng của từng người (yêu thích, nghe gần đây) không cache.
    /// </summary>
    public async Task<IActionResult> Index()
    {
        var shortCache = TimeSpan.FromSeconds(60);

        var trending = await _cache.GetOrCreateAsync(CacheKeys.HomeTrending, async () =>
            await _music.Discoverable()
                .OrderByDescending(s => s.Plays.Count(p => p.PlayedAt >= DateTime.Today.AddDays(-7)))
                .ThenByDescending(s => s.PlayCount)
                .Take(10)
                .Select(Projections.SongCard).ToListAsync(), shortCache);

        var newest = await _cache.GetOrCreateAsync(CacheKeys.HomeNewest, async () =>
            await _music.Discoverable()
                .OrderByDescending(s => s.CreatedAt)
                .Take(6)
                .Select(Projections.SongCard).ToListAsync(), shortCache);

        var playlists = await _cache.GetOrCreateAsync(CacheKeys.HomePlaylists, async () =>
            await _context.Playlists.AsNoTracking()
                .Where(p => p.IsPublic && p.Items.Any())
                .OrderByDescending(p => p.UpdatedAt)
                .Take(4)
                .Select(Projections.PlaylistCard).ToListAsync(), shortCache);

        var counters = await _cache.GetOrCreateAsync(CacheKeys.HomeCounters, async () => new HomeCounters
        {
            Songs = await _music.Discoverable().CountAsync(),
            Members = await _context.Users.CountAsync(),
            Playlists = await _context.Playlists.CountAsync(p => p.IsPublic),
            Plays = await _context.Songs.SumAsync(s => s.PlayCount)
        }, shortCache);

        var genres = await GenreChipsAsync();

        // Tạo bản sao để đánh dấu yêu thích theo người xem mà không làm bẩn dữ liệu trong cache.
        var trendingView = trending.Select(Clone).ToList();
        var newestView = newest.Select(Clone).ToList();
        var userId = User.UserId();
        await _music.MarkFavoritesAsync(trendingView.Concat(newestView), userId);

        var model = new HomeViewModel
        {
            Counters = counters,
            Trending = trendingView,
            Newest = newestView,
            Playlists = playlists,
            Genres = genres,
            RecentlyPlayed = userId is null ? Array.Empty<SongCardViewModel>() : await _music.RecentlyPlayedAsync(userId, 6),
            GeneratedAt = DateTime.Now
        };
        return View(model);
    }

    public IActionResult About() => View();

    /// <summary>Lưu lựa chọn giao diện sáng / tối vào cookie (1 năm), gọi bằng Fetch API.</summary>
    [HttpPost]
    public IActionResult SetTheme(string theme)
    {
        var value = theme == "light" ? "light" : "dark";
        Response.Cookies.Append(ThemeCookie, value, new CookieOptions
        {
            Expires = DateTimeOffset.Now.AddYears(1),
            HttpOnly = false,           // cookie chỉ chứa tuỳ chọn giao diện, không nhạy cảm
            SameSite = SameSiteMode.Lax,
            IsEssential = true
        });
        return Json(new { ok = true, theme = value });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    [Route("Home/StatusCode")]
    public IActionResult StatusCodePage(int code)
    {
        ViewBag.Code = code;
        Response.StatusCode = code;
        return View("StatusCode");
    }

    private Task<List<GenreChipViewModel>> GenreChipsAsync() =>
        _cache.GetOrCreateAsync(CacheKeys.ActiveGenres, async () =>
            await _context.Genres.AsNoTracking()
                .Where(g => g.IsActive)
                .OrderBy(g => g.Name)
                .Select(g => new GenreChipViewModel
                {
                    Id = g.Id,
                    Name = g.Name,
                    ColorHex = g.ColorHex,
                    SongCount = g.Songs.Count(s => s.Status == SongStatus.Approved && s.Visibility == SongVisibility.Public)
                })
                .ToListAsync(), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(2));

    private static SongCardViewModel Clone(SongCardViewModel s) => new()
    {
        Id = s.Id, Title = s.Title, Artist = s.Artist, Album = s.Album, GenreId = s.GenreId, GenreName = s.GenreName,
        GenreColor = s.GenreColor, UploaderId = s.UploaderId, UploaderName = s.UploaderName, DurationSeconds = s.DurationSeconds,
        PlayCount = s.PlayCount, FavoriteCount = s.FavoriteCount, HasCover = s.HasCover, Status = s.Status,
        Visibility = s.Visibility, CreatedAt = s.CreatedAt
    };
}

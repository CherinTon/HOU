using System.Text.Json;
using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Models;
using MelodyShare.Services;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

public class SongsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IMusicService _music;
    private readonly IFileStorage _storage;
    private readonly ICacheService _cache;
    private readonly ILogger<SongsController> _logger;

    public SongsController(ApplicationDbContext context, IMusicService music, IFileStorage storage,
        ICacheService cache, ILogger<SongsController> logger)
    {
        _context = context;
        _music = music;
        _storage = storage;
        _cache = cache;
        _logger = logger;
    }

    // ===================== Khám phá & tìm kiếm =====================

    /// <summary>Trang khám phá: lần đầu render cả trang, các lần lọc sau gọi <see cref="Search"/> bằng AJAX.</summary>
    public async Task<IActionResult> Index([FromQuery] SongQuery query)
    {
        var result = await _music.SearchAsync(query, User.UserId());
        RememberSearch(query.Keyword);
        ViewBag.Query = query;
        ViewBag.Genres = await GenreSelectAsync(query.GenreId, activeOnly: true);
        ViewBag.RecentSearches = RecentSearches();
        return View(result);
    }

    /// <summary>AJAX: trả về Partial View danh sách bài hát theo bộ lọc (không tải lại trang).</summary>
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] SongQuery query)
    {
        var result = await _music.SearchAsync(query, User.UserId());
        RememberSearch(query.Keyword);
        return PartialView("_SongGrid", result);
    }

    // ===================== Chi tiết & chia sẻ =====================

    public async Task<IActionResult> Details(int id)
    {
        var song = await _context.Songs.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        if (song is null || !SongAccess.CanListen(song, User.UserId(), User.IsStaff()))
        {
            // Không tiết lộ bài hát riêng tư / chưa duyệt có tồn tại hay không.
            return NotFound();
        }

        return View("Details", await BuildDetailsAsync(song, viaShareLink: false));
    }

    /// <summary>Link chia sẻ /s/{token}: mở được cả bài "chỉ người có link".</summary>
    [HttpGet]
    public async Task<IActionResult> Shared(string token)
    {
        if (!ShareCode.LooksValid(token))
        {
            return NotFound();
        }

        var song = await _context.Songs.AsNoTracking().FirstOrDefaultAsync(s => s.ShareToken == token);
        if (song is null || !SongAccess.CanListen(song, User.UserId(), User.IsStaff(), hasShareToken: true))
        {
            return NotFound();
        }

        ViewBag.ViaShareLink = true;
        return View("Details", await BuildDetailsAsync(song, viaShareLink: true));
    }

    /// <summary>AJAX: ghi nhận một lượt bấm chia sẻ (sao chép link / mạng xã hội).</summary>
    [HttpPost]
    public async Task<IActionResult> ShareClicked(int id)
    {
        var updated = await _context.Songs.Where(s => s.Id == id && s.Status == SongStatus.Approved)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.ShareCount, s => s.ShareCount + 1));
        if (updated == 0)
        {
            return NotFound(new { ok = false });
        }

        var count = await _context.Songs.Where(s => s.Id == id).Select(s => s.ShareCount).FirstAsync();
        return Json(new { ok = true, count });
    }

    // ===================== Phát nhạc =====================

    /// <summary>
    /// Phát file nhạc. File nằm ngoài wwwroot nên chỉ tải được qua action này, sau khi kiểm tra quyền.
    /// enableRangeProcessing cho phép trình duyệt tua (HTTP 206 Partial Content).
    /// </summary>
    [HttpGet]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Stream(int id, string? t)
    {
        var song = await _context.Songs.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        if (song is null || !SongAccess.CanListen(song, User.UserId(), User.IsStaff(), hasShareToken: t == song.ShareToken))
        {
            return NotFound();
        }

        var path = _storage.AudioPath(song.AudioFileName);
        if (!System.IO.File.Exists(path))
        {
            _logger.LogWarning("Thiếu file nhạc {File} của bài {Id}", song.AudioFileName, song.Id);
            return NotFound();
        }

        return PhysicalFile(path, song.ContentType, enableRangeProcessing: true);
    }

    /// <summary>Ảnh bìa (nếu có). Trình duyệt được phép cache 1 ngày.</summary>
    [HttpGet]
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Cover(int id)
    {
        var song = await _context.Songs.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new { s.CoverFileName, s.Status, s.Visibility, s.UploaderId, s.ShareToken })
            .FirstOrDefaultAsync();
        if (song?.CoverFileName is null
            || !SongAccess.CanListen(song.Status, song.Visibility, song.UploaderId, User.UserId(), User.IsStaff(), hasShareToken: song.Visibility == SongVisibility.Unlisted))
        {
            return NotFound();
        }

        var path = _storage.CoverPath(song.CoverFileName);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return System.IO.File.Exists(path)
            ? PhysicalFile(path, MediaInspector.ImageTypes.GetValueOrDefault(ext, "image/jpeg"))
            : NotFound();
    }

    /// <summary>
    /// AJAX: trình phát gọi khi người dùng đã nghe được vài giây. Dùng Session để không đếm trùng
    /// khi cùng một người bấm phát lại liên tục (mỗi bài tối đa 1 lượt / 30 giây / phiên).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Played(int id, string? t)
    {
        var song = await _context.Songs.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new { s.Status, s.Visibility, s.UploaderId, s.ShareToken })
            .FirstOrDefaultAsync();
        if (song is null || !SongAccess.CanListen(song.Status, song.Visibility, song.UploaderId, User.UserId(), User.IsStaff(), t == song.ShareToken))
        {
            return NotFound(new { ok = false });
        }

        var key = SessionKeys.PlayedPrefix + id;
        var last = HttpContext.Session.GetString(key);
        if (last is not null && DateTime.TryParse(last, out var at) && DateTime.Now - at < TimeSpan.FromSeconds(30))
        {
            return Json(new { ok = true, counted = false });
        }

        HttpContext.Session.SetString(key, DateTime.Now.ToString("O"));
        await _music.RecordPlayAsync(id, User.UserId());
        var count = await _context.Songs.Where(s => s.Id == id).Select(s => s.PlayCount).FirstAsync();
        return Json(new { ok = true, counted = true, count });
    }

    // ===================== Tải nhạc lên =====================

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Upload()
    {
        await LoadFormLookupsAsync(null);
        return View(new SongUploadViewModel());
    }

    [Authorize]
    [HttpPost]
    [RequestSizeLimit(25L * 1024 * 1024)]
    public async Task<IActionResult> Upload(SongUploadViewModel model)
    {
        if (model.AudioFile is null || model.AudioFile.Length == 0)
        {
            ModelState.AddModelError(nameof(model.AudioFile), "Vui lòng chọn file nhạc.");
        }

        await ValidateGenreAsync(model.GenreId, nameof(model.GenreId));
        if (!ModelState.IsValid)
        {
            await LoadFormLookupsAsync(model.GenreId);
            return View(model);
        }

        var audio = await _storage.SaveAudioAsync(model.AudioFile!);
        if (!audio.Succeeded)
        {
            ModelState.AddModelError(nameof(model.AudioFile), audio.Error!);
            await LoadFormLookupsAsync(model.GenreId);
            return View(model);
        }

        string? cover = null;
        if (model.CoverFile is { Length: > 0 })
        {
            var coverResult = await _storage.SaveCoverAsync(model.CoverFile);
            if (!coverResult.Succeeded)
            {
                _storage.DeleteAudio(audio.File!.FileName);
                ModelState.AddModelError(nameof(model.CoverFile), coverResult.Error!);
                await LoadFormLookupsAsync(model.GenreId);
                return View(model);
            }

            cover = coverResult.File!.FileName;
        }

        // Thành viên đăng bài phải chờ duyệt; ban quản trị đăng thì được duyệt ngay.
        var isStaff = User.IsStaff();
        var song = new Song
        {
            Title = model.Title.Trim(),
            Artist = model.Artist.Trim(),
            Album = Clean(model.Album),
            GenreId = model.GenreId!.Value,
            Description = Clean(model.Description),
            Lyrics = Clean(model.Lyrics),
            Visibility = model.Visibility,
            UploaderId = User.UserId()!,
            AudioFileName = audio.File!.FileName,
            OriginalFileName = Path.GetFileName(model.AudioFile!.FileName),
            ContentType = audio.File.ContentType,
            FileSize = audio.File.Size,
            DurationSeconds = audio.File.DurationSeconds > 0 ? audio.File.DurationSeconds : Math.Clamp(model.DurationSeconds, 0, 3600),
            CoverFileName = cover,
            Status = isStaff ? SongStatus.Approved : SongStatus.Pending,
            ModeratedById = isStaff ? User.UserId() : null,
            ModeratedAt = isStaff ? DateTime.Now : null,
            ShareToken = await NewShareTokenAsync(),
            CreatedAt = DateTime.Now
        };

        _context.Songs.Add(song);
        await _context.SaveChangesAsync();
        _cache.InvalidateAll();

        TempData["Success"] = isStaff
            ? $"Đã đăng \"{song.Title}\"."
            : $"Đã tải lên \"{song.Title}\". Bài hát sẽ hiển thị công khai sau khi được kiểm duyệt.";
        return RedirectToAction(nameof(Details), new { id = song.Id });
    }

    // ===================== Sửa / xoá =====================

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var song = await _context.Songs.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        if (song is null)
        {
            return NotFound();
        }

        if (!SongAccess.CanEdit(song.UploaderId, User.UserId(), User.IsStaff()))
        {
            return Forbid();
        }

        await LoadFormLookupsAsync(song.GenreId);
        return View(new SongEditViewModel
        {
            Id = song.Id,
            Title = song.Title,
            Artist = song.Artist,
            Album = song.Album,
            GenreId = song.GenreId,
            Description = song.Description,
            Lyrics = song.Lyrics,
            Visibility = song.Visibility,
            HasCover = song.CoverFileName != null,
            Status = song.Status
        });
    }

    [Authorize]
    [HttpPost]
    [RequestSizeLimit(5L * 1024 * 1024)]
    public async Task<IActionResult> Edit(int id, SongEditViewModel model)
    {
        var song = await _context.Songs.FirstOrDefaultAsync(s => s.Id == id);
        if (song is null)
        {
            return NotFound();
        }

        if (!SongAccess.CanEdit(song.UploaderId, User.UserId(), User.IsStaff()))
        {
            return Forbid();
        }

        await ValidateGenreAsync(model.GenreId, nameof(model.GenreId), currentGenreId: song.GenreId);
        if (!ModelState.IsValid)
        {
            model.HasCover = song.CoverFileName != null;
            model.Status = song.Status;
            await LoadFormLookupsAsync(model.GenreId);
            return View(model);
        }

        if (model.CoverFile is { Length: > 0 })
        {
            var coverResult = await _storage.SaveCoverAsync(model.CoverFile);
            if (!coverResult.Succeeded)
            {
                ModelState.AddModelError(nameof(model.CoverFile), coverResult.Error!);
                model.HasCover = song.CoverFileName != null;
                model.Status = song.Status;
                await LoadFormLookupsAsync(model.GenreId);
                return View(model);
            }

            _storage.DeleteCover(song.CoverFileName);
            song.CoverFileName = coverResult.File!.FileName;
        }
        else if (model.RemoveCover)
        {
            _storage.DeleteCover(song.CoverFileName);
            song.CoverFileName = null;
        }

        // Chỉ cập nhật các trường được phép sửa (chống over-posting: không nhận Status, UploaderId... từ form).
        song.Title = model.Title.Trim();
        song.Artist = model.Artist.Trim();
        song.Album = Clean(model.Album);
        song.GenreId = model.GenreId!.Value;
        song.Description = Clean(model.Description);
        song.Lyrics = Clean(model.Lyrics);
        song.Visibility = model.Visibility;
        song.UpdatedAt = DateTime.Now;

        // Bài bị từ chối được người đăng sửa lại => gửi duyệt lại.
        if (song.Status == SongStatus.Rejected && song.UploaderId == User.UserId())
        {
            song.Status = SongStatus.Pending;
            TempData["Info"] = "Bài hát đã được gửi kiểm duyệt lại.";
        }

        await _context.SaveChangesAsync();
        _cache.InvalidateAll();
        TempData["Success"] = "Đã cập nhật bài hát.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var song = await _context.Songs.FirstOrDefaultAsync(s => s.Id == id);
        if (song is null)
        {
            return NotFound();
        }

        if (!SongAccess.CanEdit(song.UploaderId, User.UserId(), User.IsStaff()))
        {
            return Forbid();
        }

        var audio = song.AudioFileName;
        var cover = song.CoverFileName;
        _context.Songs.Remove(song);       // Cascade: yêu thích, playlist, bình luận, báo cáo, lượt nghe
        await _context.SaveChangesAsync();
        _storage.DeleteAudio(audio);
        _storage.DeleteCover(cover);
        _cache.InvalidateAll();

        TempData["Success"] = $"Đã xoá bài hát \"{song.Title}\".";
        return song.UploaderId == User.UserId() ? RedirectToAction(nameof(Mine)) : RedirectToAction("Index", "Moderation");
    }

    // ===================== Bài hát của tôi =====================

    [Authorize]
    public async Task<IActionResult> Mine(SongStatus? status)
    {
        var userId = User.UserId()!;
        var query = _context.Songs.AsNoTracking().Where(s => s.UploaderId == userId);
        ViewBag.Counts = await query.GroupBy(s => s.Status).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        if (status.HasValue)
        {
            query = query.Where(s => s.Status == status.Value);
        }

        var songs = await query.OrderByDescending(s => s.CreatedAt).Select(Projections.SongCard).ToListAsync();
        await _music.MarkFavoritesAsync(songs, userId);
        ViewBag.Status = status;
        ViewBag.Notes = await _context.Songs.AsNoTracking()
            .Where(s => s.UploaderId == userId && s.ModerationNote != null && s.Status != SongStatus.Approved)
            .ToDictionaryAsync(s => s.Id, s => s.ModerationNote!);
        return View(songs);
    }

    // ===================== Báo cáo vi phạm =====================

    /// <summary>AJAX: thành viên báo cáo bài hát vi phạm.</summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Report(int id, ReportReason reason, string? details)
    {
        if (!Enum.IsDefined(reason))
        {
            return BadRequest(new { ok = false, message = "Lý do không hợp lệ." });
        }

        var song = await _context.Songs.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        var userId = User.UserId()!;
        if (song is null || !SongAccess.CanListen(song, userId, User.IsStaff(), hasShareToken: true))
        {
            return NotFound(new { ok = false, message = "Không tìm thấy bài hát." });
        }

        if (song.UploaderId == userId)
        {
            return BadRequest(new { ok = false, message = "Bạn không thể báo cáo bài hát của chính mình." });
        }

        if (await _context.ContentReports.AnyAsync(r => r.SongId == id && r.ReporterId == userId && r.Status == ReportStatus.Open))
        {
            return Json(new { ok = false, message = "Bạn đã báo cáo bài hát này, ban kiểm duyệt đang xử lý." });
        }

        _context.ContentReports.Add(new ContentReport
        {
            SongId = id,
            ReporterId = userId,
            Reason = reason,
            Details = Clean(details)?[..Math.Min(details!.Trim().Length, 500)],
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        _cache.Remove(CacheKeys.PendingCount);
        return Json(new { ok = true, message = "Cảm ơn bạn! Báo cáo đã được gửi tới ban kiểm duyệt." });
    }

    // ===================== Hàm dùng chung =====================

    private async Task<SongDetailsViewModel> BuildDetailsAsync(Song song, bool viaShareLink)
    {
        var userId = User.UserId();
        var card = await _context.Songs.AsNoTracking().Where(s => s.Id == song.Id).Select(Projections.SongCard).FirstAsync();
        await _music.MarkFavoritesAsync(new[] { card }, userId);

        var related = await _music.Discoverable()
            .Where(s => s.Id != song.Id && (s.GenreId == song.GenreId || s.Artist == song.Artist))
            .OrderByDescending(s => s.PlayCount)
            .Take(5)
            .Select(Projections.SongCard)
            .ToListAsync();

        if (userId is not null && SongAccess.CanCollect(song.Status, song.Visibility, song.UploaderId, userId))
        {
            ViewBag.MyPlaylists = await _context.Playlists.AsNoTracking()
                .Where(p => p.OwnerId == userId)
                .OrderByDescending(p => p.UpdatedAt)
                .Select(p => new { p.Id, p.Name, Has = p.Items.Any(i => i.SongId == song.Id) })
                .ToListAsync();
        }

        ViewBag.ShareUrl = $"{Request.Scheme}://{Request.Host}/s/{song.ShareToken}";
        ViewBag.StreamQuery = song.Visibility == SongVisibility.Unlisted && viaShareLink ? $"?t={song.ShareToken}" : string.Empty;

        return new SongDetailsViewModel
        {
            Card = card,
            Description = song.Description,
            Lyrics = song.Lyrics,
            ShareToken = song.ShareToken,
            ShareCount = song.ShareCount,
            ModerationNote = song.ModerationNote,
            CanEdit = SongAccess.CanEdit(song.UploaderId, userId, User.IsStaff()),
            CanModerate = User.IsStaff(),
            IsAuthenticated = userId is not null,
            CommentCount = await _context.Comments.CountAsync(c => c.SongId == song.Id && !c.IsHidden),
            PlaylistCount = await _context.PlaylistSongs.CountAsync(i => i.SongId == song.Id),
            Related = related
        };
    }

    private async Task LoadFormLookupsAsync(int? selected)
    {
        ViewBag.Genres = await GenreSelectAsync(selected, activeOnly: true, includeId: selected);
        ViewBag.MaxAudioMb = _storage.MaxAudioBytes / 1024 / 1024;
        ViewBag.AllowedAudio = MediaInspector.AllowedAudioList;
    }

    private async Task<SelectList> GenreSelectAsync(int? selected, bool activeOnly, int? includeId = null)
    {
        var genres = await _context.Genres.AsNoTracking()
            .Where(g => !activeOnly || g.IsActive || g.Id == includeId)
            .OrderBy(g => g.Name)
            .Select(g => new { g.Id, g.Name })
            .ToListAsync();
        return new SelectList(genres, "Id", "Name", selected);
    }

    private async Task ValidateGenreAsync(int? genreId, string key, int? currentGenreId = null)
    {
        if (genreId.HasValue && !await _context.Genres.AnyAsync(g => g.Id == genreId && (g.IsActive || g.Id == currentGenreId)))
        {
            ModelState.AddModelError(key, "Thể loại không hợp lệ.");
        }
    }

    private async Task<string> NewShareTokenAsync()
    {
        while (true)
        {
            var token = ShareCode.Create();
            if (!await _context.Songs.AnyAsync(s => s.ShareToken == token))
            {
                return token;
            }
        }
    }

    /// <summary>Lưu 5 từ khoá tìm kiếm gần nhất vào Session để gợi ý lại.</summary>
    private void RememberSearch(string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return;
        }

        var list = RecentSearches();
        var value = keyword.Trim();
        if (value.Length > 40)
        {
            return;
        }

        list.RemoveAll(k => string.Equals(k, value, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, value);
        HttpContext.Session.SetString(SessionKeys.RecentSearches, JsonSerializer.Serialize(list.Take(5)));
    }

    private List<string> RecentSearches()
    {
        var json = HttpContext.Session.GetString(SessionKeys.RecentSearches);
        return string.IsNullOrEmpty(json) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

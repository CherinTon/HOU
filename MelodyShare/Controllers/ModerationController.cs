using MelodyShare.Data;
using MelodyShare.Extensions;
using MelodyShare.Models;
using MelodyShare.Services;
using MelodyShare.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Controllers;

/// <summary>Quản trị nội dung: duyệt bài hát mới, ẩn bài vi phạm, xử lý báo cáo. Chỉ Admin và Moderator.</summary>
[Authorize(Roles = AppRoles.Staff)]
public class ModerationController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ICacheService _cache;

    public ModerationController(ApplicationDbContext context, ICacheService cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<IActionResult> Index(string tab = "pending")
    {
        tab = tab is "pending" or "reports" or "hidden" or "rejected" or "all" ? tab : "pending";
        var model = new ModerationPageViewModel
        {
            Tab = tab,
            PendingCount = await _context.Songs.CountAsync(s => s.Status == SongStatus.Pending),
            OpenReportCount = await _context.ContentReports.CountAsync(r => r.Status == ReportStatus.Open),
            HiddenCount = await _context.Songs.CountAsync(s => s.Status == SongStatus.Hidden)
        };

        if (tab == "reports")
        {
            model.Reports = await _context.ContentReports.AsNoTracking()
                .OrderBy(r => r.Status).ThenByDescending(r => r.CreatedAt)
                .Take(100)
                .Select(r => new ReportRowViewModel
                {
                    Id = r.Id,
                    SongId = r.SongId,
                    SongTitle = r.Song!.Title,
                    SongArtist = r.Song!.Artist,
                    SongStatus = r.Song!.Status,
                    ReporterName = r.Reporter!.DisplayName,
                    Reason = r.Reason,
                    Details = r.Details,
                    Status = r.Status,
                    CreatedAt = r.CreatedAt,
                    HandledByName = r.HandledBy != null ? r.HandledBy.DisplayName : null,
                    HandledAt = r.HandledAt,
                    HandlerNote = r.HandlerNote
                })
                .ToListAsync();
        }
        else
        {
            var query = _context.Songs.AsNoTracking();
            query = tab switch
            {
                "hidden" => query.Where(s => s.Status == SongStatus.Hidden),
                "rejected" => query.Where(s => s.Status == SongStatus.Rejected),
                "all" => query,
                _ => query.Where(s => s.Status == SongStatus.Pending)
            };

            model.Songs = await query
                .OrderBy(s => s.Status == SongStatus.Pending ? 0 : 1)
                .ThenByDescending(s => s.CreatedAt)
                .Take(100)
                .Select(s => new ModerationItemViewModel
                {
                    Song = new SongCardViewModel
                    {
                        Id = s.Id, Title = s.Title, Artist = s.Artist, Album = s.Album, GenreId = s.GenreId,
                        GenreName = s.Genre!.Name, GenreColor = s.Genre!.ColorHex, UploaderId = s.UploaderId,
                        UploaderName = s.Uploader!.DisplayName, DurationSeconds = s.DurationSeconds, PlayCount = s.PlayCount,
                        FavoriteCount = s.Favorites.Count, HasCover = s.CoverFileName != null, Status = s.Status,
                        Visibility = s.Visibility, CreatedAt = s.CreatedAt
                    },
                    ModerationNote = s.ModerationNote,
                    OpenReports = s.Reports.Count(r => r.Status == ReportStatus.Open),
                    OriginalFileName = s.OriginalFileName ?? string.Empty,
                    FileSize = s.FileSize
                })
                .ToListAsync();
        }

        return View(model);
    }

    /// <summary>AJAX: đổi trạng thái kiểm duyệt của bài hát (duyệt / từ chối / ẩn / khôi phục).</summary>
    [HttpPost]
    public async Task<IActionResult> SetStatus(int id, SongStatus status, string? note)
    {
        if (!Enum.IsDefined(status) || status == SongStatus.Pending)
        {
            return BadRequest(new { ok = false, message = "Trạng thái không hợp lệ." });
        }

        if (status is SongStatus.Rejected or SongStatus.Hidden && string.IsNullOrWhiteSpace(note))
        {
            return BadRequest(new { ok = false, message = "Vui lòng ghi lý do để người đăng biết." });
        }

        var song = await _context.Songs.FirstOrDefaultAsync(s => s.Id == id);
        if (song is null)
        {
            return NotFound(new { ok = false, message = "Không tìm thấy bài hát." });
        }

        song.Status = status;
        song.ModerationNote = status == SongStatus.Approved ? null : note!.Trim()[..Math.Min(note.Trim().Length, 300)];
        song.ModeratedById = User.UserId();
        song.ModeratedAt = DateTime.Now;
        await _context.SaveChangesAsync();
        _cache.InvalidateAll();

        var label = status.DisplayName().ToLowerInvariant();
        return Json(new
        {
            ok = true,
            status = status.ToString(),
            label = status.DisplayName(),
            badge = status.StatusBadge(),
            message = $"\"{song.Title}\": {label}."
        });
    }

    /// <summary>AJAX: xử lý báo cáo vi phạm. hideSong = true thì ẩn luôn bài hát bị báo cáo.</summary>
    [HttpPost]
    public async Task<IActionResult> HandleReport(int id, ReportStatus status, bool hideSong, string? note)
    {
        if (status is not (ReportStatus.Resolved or ReportStatus.Dismissed))
        {
            return BadRequest(new { ok = false, message = "Trạng thái không hợp lệ." });
        }

        var report = await _context.ContentReports.Include(r => r.Song).FirstOrDefaultAsync(r => r.Id == id);
        if (report is null)
        {
            return NotFound(new { ok = false, message = "Không tìm thấy báo cáo." });
        }

        if (report.Status != ReportStatus.Open)
        {
            return BadRequest(new { ok = false, message = "Báo cáo này đã được xử lý." });
        }

        report.Status = status;
        report.HandledById = User.UserId();
        report.HandledAt = DateTime.Now;
        report.HandlerNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 300)];

        if (status == ReportStatus.Resolved && hideSong && report.Song is not null)
        {
            report.Song.Status = SongStatus.Hidden;
            report.Song.ModerationNote = $"Ẩn theo báo cáo: {report.Reason.DisplayName()}.";
            report.Song.ModeratedById = User.UserId();
            report.Song.ModeratedAt = DateTime.Now;
        }

        await _context.SaveChangesAsync();
        _cache.InvalidateAll();
        return Json(new
        {
            ok = true,
            label = status.DisplayName(),
            message = status == ReportStatus.Dismissed ? "Đã bỏ qua báo cáo." : hideSong ? "Đã xử lý và ẩn bài hát." : "Đã đánh dấu đã xử lý."
        });
    }

    /// <summary>AJAX: số bài chờ duyệt + báo cáo mở, hiện trên huy hiệu menu (cache 30 giây).</summary>
    [HttpGet]
    public async Task<IActionResult> Badge()
    {
        var count = await _cache.GetOrCreateAsync(CacheKeys.PendingCount, async () =>
            await _context.Songs.CountAsync(s => s.Status == SongStatus.Pending)
            + await _context.ContentReports.CountAsync(r => r.Status == ReportStatus.Open), TimeSpan.FromSeconds(30));
        return Json(new { count });
    }
}

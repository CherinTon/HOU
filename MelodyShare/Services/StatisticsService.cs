using MelodyShare.Data;
using MelodyShare.Models;
using MelodyShare.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Services;

public interface IStatisticsService
{
    Task<StatisticsViewModel> GetSummaryAsync();

    Task<ChartDataViewModel> GetChartDataAsync();

    Task<IReadOnlyList<SongCardViewModel>> TopSongsAsync(int take);

    void Refresh();
}

/// <summary>Tổng hợp số liệu thống kê. Kết quả được cache 2 phút vì truy vấn gom nhóm khá nặng.</summary>
public class StatisticsService : IStatisticsService
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(2);

    private readonly ApplicationDbContext _context;
    private readonly ICacheService _cache;
    private readonly IFileStorage _storage;

    public StatisticsService(ApplicationDbContext context, ICacheService cache, IFileStorage storage)
    {
        _context = context;
        _cache = cache;
        _storage = storage;
    }

    public void Refresh()
    {
        _cache.Remove(CacheKeys.Statistics);
        _cache.Remove(CacheKeys.Statistics + ":chart");
    }

    public Task<StatisticsViewModel> GetSummaryAsync() =>
        _cache.GetOrCreateAsync(CacheKeys.Statistics, async () =>
        {
            var now = DateTime.Now;
            var memberIds = from ur in _context.UserRoles
                            join r in _context.Roles on ur.RoleId equals r.Id
                            where r.Name == AppRoles.Member
                            select ur.UserId;

            var model = new StatisticsViewModel
            {
                TotalSongs = await _context.Songs.CountAsync(),
                ApprovedSongs = await _context.Songs.CountAsync(s => s.Status == SongStatus.Approved),
                PendingSongs = await _context.Songs.CountAsync(s => s.Status == SongStatus.Pending),
                TotalPlays = await _context.Songs.SumAsync(s => s.PlayCount),
                PlaysLast7Days = await _context.PlayHistories.CountAsync(p => p.PlayedAt >= now.Date.AddDays(-6)),
                Members = await memberIds.CountAsync(),
                NewMembers30Days = await _context.Users.CountAsync(u => u.JoinedOn >= now.AddDays(-30)),
                Playlists = await _context.Playlists.CountAsync(),
                Favorites = await _context.Favorites.CountAsync(),
                OpenReports = await _context.ContentReports.CountAsync(r => r.Status == ReportStatus.Open),
                StorageBytes = _storage.TotalAudioBytes(),
                TopSongs = await TopSongsAsync(10),
                TopUploaders = await _context.Users.AsNoTracking()
                    .Where(u => u.Songs.Any())
                    .Select(u => new TopUploaderViewModel
                    {
                        Id = u.Id,
                        Name = u.DisplayName,
                        SongCount = u.Songs.Count,
                        Plays = u.Songs.Sum(s => s.PlayCount),
                        // Đếm phẳng trên bảng Favorites (SQL Server không cho SUM lồng COUNT).
                        Favorites = _context.Favorites.Count(f => f.Song!.UploaderId == u.Id)
                    })
                    .OrderByDescending(x => x.Plays)
                    .Take(5)
                    .ToListAsync(),
                GeneratedAt = now
            };
            return model;
        }, CacheTime);

    public async Task<IReadOnlyList<SongCardViewModel>> TopSongsAsync(int take) =>
        await _context.Songs.AsNoTracking()
            .Where(s => s.Status == SongStatus.Approved)
            .OrderByDescending(s => s.PlayCount)
            .ThenByDescending(s => s.Favorites.Count)
            .Take(take)
            .Select(Projections.SongCard)
            .ToListAsync();

    public Task<ChartDataViewModel> GetChartDataAsync() =>
        _cache.GetOrCreateAsync(CacheKeys.Statistics + ":chart", async () =>
        {
            var today = DateTime.Today;
            var from = today.AddDays(-13);

            // Lượt nghe 14 ngày gần nhất (gom theo ngày trên SQL Server).
            var perDay = await _context.PlayHistories.AsNoTracking()
                .Where(p => p.PlayedAt >= from)
                .GroupBy(p => p.PlayedAt.Date)
                .Select(g => new { Day = g.Key, Count = g.Count() })
                .ToListAsync();
            var days = Enumerable.Range(0, 14).Select(i => from.AddDays(i)).ToList();

            // Lượt nghe theo thể loại.
            var perGenre = await _context.Genres.AsNoTracking()
                .Select(g => new { g.Name, g.ColorHex, Plays = g.Songs.Sum(s => s.PlayCount) })
                .Where(x => x.Plays > 0)
                .OrderByDescending(x => x.Plays)
                .ToListAsync();

            // Số bài tải lên 6 tháng gần nhất.
            var monthStart = new DateTime(today.Year, today.Month, 1).AddMonths(-5);
            var perMonth = await _context.Songs.AsNoTracking()
                .Where(s => s.CreatedAt >= monthStart)
                .GroupBy(s => new { s.CreatedAt.Year, s.CreatedAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
                .ToListAsync();
            var months = Enumerable.Range(0, 6).Select(i => monthStart.AddMonths(i)).ToList();

            var top = await TopSongsAsync(5);

            return new ChartDataViewModel
            {
                DayLabels = days.Select(d => d.ToString("dd/MM")).ToList(),
                DayPlays = days.Select(d => perDay.FirstOrDefault(x => x.Day == d)?.Count ?? 0).ToList(),
                GenreLabels = perGenre.Select(x => x.Name).ToList(),
                GenrePlays = perGenre.Select(x => x.Plays).ToList(),
                GenreColors = perGenre.Select(x => x.ColorHex).ToList(),
                MonthLabels = months.Select(m => m.ToString("MM/yyyy")).ToList(),
                MonthUploads = months.Select(m => perMonth.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Count ?? 0).ToList(),
                TopLabels = top.Select(s => s.Title).ToList(),
                TopPlays = top.Select(s => s.PlayCount).ToList(),
                GeneratedAt = DateTime.Now.ToString("HH:mm:ss dd/MM/yyyy")
            };
        }, CacheTime);
}

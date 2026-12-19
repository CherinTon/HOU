using MelodyShare.Data;
using MelodyShare.Models;
using MelodyShare.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Services;

/// <summary>Kết quả bật / tắt yêu thích.</summary>
public record FavoriteResult(bool Succeeded, bool IsFavorite, int Count, string? Error = null);

public interface IMusicService
{
    /// <summary>Bài hát hiện ở trang khám phá: đã duyệt + công khai.</summary>
    IQueryable<Song> Discoverable();

    Task<PagedResult<SongCardViewModel>> SearchAsync(SongQuery query, string? viewerId);

    Task MarkFavoritesAsync(IEnumerable<SongCardViewModel> songs, string? viewerId);

    Task<FavoriteResult> ToggleFavoriteAsync(string userId, int songId);

    /// <summary>Ghi nhận một lượt nghe (tăng PlayCount + thêm lịch sử).</summary>
    Task RecordPlayAsync(int songId, string? userId);

    Task<IReadOnlyList<SongCardViewModel>> RecentlyPlayedAsync(string userId, int take);
}

public class MusicService : IMusicService
{
    public const int MaxPageSize = 48;

    private readonly ApplicationDbContext _context;

    public MusicService(ApplicationDbContext context)
    {
        _context = context;
    }

    public IQueryable<Song> Discoverable() =>
        _context.Songs.AsNoTracking()
            .Where(s => s.Status == SongStatus.Approved && s.Visibility == SongVisibility.Public);

    public async Task<PagedResult<SongCardViewModel>> SearchAsync(SongQuery query, string? viewerId)
    {
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var songs = Discoverable();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            songs = songs.Where(s => s.Title.Contains(keyword)
                                     || s.Artist.Contains(keyword)
                                     || (s.Album != null && s.Album.Contains(keyword))
                                     || s.Uploader!.DisplayName.Contains(keyword));
        }

        if (query.GenreId.HasValue)
        {
            songs = songs.Where(s => s.GenreId == query.GenreId.Value);
        }

        songs = query.Sort switch
        {
            SongSort.MostPlayed => songs.OrderByDescending(s => s.PlayCount).ThenByDescending(s => s.Id),
            SongSort.MostLiked => songs.OrderByDescending(s => s.Favorites.Count).ThenByDescending(s => s.PlayCount),
            SongSort.Title => songs.OrderBy(s => s.Title).ThenBy(s => s.Id),
            _ => songs.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
        };

        var total = await songs.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, totalPages);

        var items = await songs.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(Projections.SongCard).ToListAsync();
        await MarkFavoritesAsync(items, viewerId);

        return new PagedResult<SongCardViewModel> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public async Task MarkFavoritesAsync(IEnumerable<SongCardViewModel> songs, string? viewerId)
    {
        var list = songs as IList<SongCardViewModel> ?? songs.ToList();
        if (string.IsNullOrEmpty(viewerId) || list.Count == 0)
        {
            return;
        }

        var ids = list.Select(s => s.Id).Distinct().ToList();
        var liked = await _context.Favorites.AsNoTracking()
            .Where(f => f.UserId == viewerId && ids.Contains(f.SongId))
            .Select(f => f.SongId).ToListAsync();
        var set = liked.ToHashSet();
        foreach (var song in list)
        {
            song.IsFavorite = set.Contains(song.Id);
        }
    }

    public async Task<FavoriteResult> ToggleFavoriteAsync(string userId, int songId)
    {
        var song = await _context.Songs.AsNoTracking()
            .Where(s => s.Id == songId)
            .Select(s => new { s.Status, s.Visibility, s.UploaderId })
            .FirstOrDefaultAsync();
        if (song is null)
        {
            return new FavoriteResult(false, false, 0, "Không tìm thấy bài hát.");
        }

        var existing = await _context.Favorites.FindAsync(userId, songId);
        if (existing is not null)
        {
            _context.Favorites.Remove(existing);
        }
        else
        {
            if (!SongAccess.CanCollect(song.Status, song.Visibility, song.UploaderId, userId))
            {
                return new FavoriteResult(false, false, 0, "Bài hát này không thể thêm vào yêu thích.");
            }

            _context.Favorites.Add(new Favorite { UserId = userId, SongId = songId, CreatedAt = DateTime.Now });
        }

        await _context.SaveChangesAsync();
        var count = await _context.Favorites.CountAsync(f => f.SongId == songId);
        return new FavoriteResult(true, existing is null, count);
    }

    public async Task RecordPlayAsync(int songId, string? userId)
    {
        _context.PlayHistories.Add(new PlayHistory { SongId = songId, UserId = userId, PlayedAt = DateTime.Now });
        await _context.SaveChangesAsync();

        // Cộng dồn bằng 1 câu UPDATE nguyên tử, tránh mất lượt khi nhiều người nghe cùng lúc.
        if (_context.Database.IsRelational())
        {
            await _context.Songs.Where(s => s.Id == songId)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.PlayCount, s => s.PlayCount + 1));
        }
        else
        {
            var song = await _context.Songs.FindAsync(songId);
            if (song is not null)
            {
                song.PlayCount++;
                await _context.SaveChangesAsync();
            }
        }
    }

    public async Task<IReadOnlyList<SongCardViewModel>> RecentlyPlayedAsync(string userId, int take)
    {
        // Lấy các bài nghe gần nhất (không trùng), chỉ giữ bài người dùng vẫn còn quyền nghe.
        var recent = await _context.PlayHistories.AsNoTracking()
            .Where(p => p.UserId == userId)
            .GroupBy(p => p.SongId)
            .Select(g => new { SongId = g.Key, Last = g.Max(p => p.PlayedAt) })
            .OrderByDescending(x => x.Last)
            .Take(take * 2)
            .ToListAsync();

        var ids = recent.Select(r => r.SongId).ToList();
        var cards = await _context.Songs.AsNoTracking()
            .Where(s => ids.Contains(s.Id)
                        && (s.UploaderId == userId || (s.Status == SongStatus.Approved && s.Visibility == SongVisibility.Public)))
            .Select(Projections.SongCard)
            .ToListAsync();

        var ordered = recent.Join(cards, r => r.SongId, c => c.Id, (_, c) => c).Take(take).ToList();
        await MarkFavoritesAsync(ordered, userId);
        return ordered;
    }
}

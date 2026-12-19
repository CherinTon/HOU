using MelodyShare.Data;
using MelodyShare.Models;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Services;

public enum OpStatus
{
    Ok,
    NotFound,
    Forbidden,
    Invalid
}

/// <summary>Kết quả một thao tác nghiệp vụ, controller dựa vào Status để trả mã HTTP phù hợp.</summary>
public record OpResult(OpStatus Status, string Message)
{
    public bool Succeeded => Status == OpStatus.Ok;

    public static OpResult Ok(string message) => new(OpStatus.Ok, message);

    public static OpResult NotFound(string message = "Không tìm thấy dữ liệu.") => new(OpStatus.NotFound, message);

    public static OpResult Forbidden(string message = "Bạn không có quyền với playlist này.") => new(OpStatus.Forbidden, message);

    public static OpResult Invalid(string message) => new(OpStatus.Invalid, message);
}

public interface IPlaylistService
{
    Task<OpResult> AddSongAsync(int playlistId, int songId, string userId);

    Task<OpResult> RemoveSongAsync(int playlistId, int songId, string userId);

    /// <summary>Đổi chỗ bài hát với bài liền trước (direction = -1) hoặc liền sau (+1).</summary>
    Task<OpResult> MoveAsync(int playlistId, int songId, int direction, string userId);

    Task<string> NewShareCodeAsync();
}

public class PlaylistService : IPlaylistService
{
    public const int MaxSongsPerPlaylist = 200;

    private readonly ApplicationDbContext _context;

    public PlaylistService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<OpResult> AddSongAsync(int playlistId, int songId, string userId)
    {
        var playlist = await _context.Playlists.FirstOrDefaultAsync(p => p.Id == playlistId);
        if (playlist is null)
        {
            return OpResult.NotFound("Không tìm thấy playlist.");
        }

        if (playlist.OwnerId != userId)
        {
            return OpResult.Forbidden();
        }

        var song = await _context.Songs.AsNoTracking()
            .Where(s => s.Id == songId)
            .Select(s => new { s.Title, s.Status, s.Visibility, s.UploaderId })
            .FirstOrDefaultAsync();
        if (song is null)
        {
            return OpResult.NotFound("Không tìm thấy bài hát.");
        }

        if (!SongAccess.CanCollect(song.Status, song.Visibility, song.UploaderId, userId))
        {
            return OpResult.Invalid("Bài hát này chưa được công khai nên không thể thêm vào playlist.");
        }

        var items = await _context.PlaylistSongs.Where(i => i.PlaylistId == playlistId).ToListAsync();
        if (items.Any(i => i.SongId == songId))
        {
            return OpResult.Invalid($"\"{song.Title}\" đã có trong playlist \"{playlist.Name}\".");
        }

        if (items.Count >= MaxSongsPerPlaylist)
        {
            return OpResult.Invalid($"Mỗi playlist tối đa {MaxSongsPerPlaylist} bài.");
        }

        _context.PlaylistSongs.Add(new PlaylistSong
        {
            PlaylistId = playlistId,
            SongId = songId,
            Position = items.Count == 0 ? 1 : items.Max(i => i.Position) + 1,
            AddedAt = DateTime.Now
        });
        playlist.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();
        return OpResult.Ok($"Đã thêm \"{song.Title}\" vào playlist \"{playlist.Name}\".");
    }

    public async Task<OpResult> RemoveSongAsync(int playlistId, int songId, string userId)
    {
        var playlist = await _context.Playlists.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == playlistId);
        if (playlist is null)
        {
            return OpResult.NotFound("Không tìm thấy playlist.");
        }

        if (playlist.OwnerId != userId)
        {
            return OpResult.Forbidden();
        }

        var item = playlist.Items.FirstOrDefault(i => i.SongId == songId);
        if (item is null)
        {
            return OpResult.NotFound("Bài hát không có trong playlist.");
        }

        playlist.Items.Remove(item);
        _context.PlaylistSongs.Remove(item);

        // Đánh số lại thứ tự 1..n cho liền mạch.
        var position = 1;
        foreach (var rest in playlist.Items.OrderBy(i => i.Position))
        {
            rest.Position = position++;
        }

        playlist.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();
        return OpResult.Ok("Đã xoá bài hát khỏi playlist.");
    }

    public async Task<OpResult> MoveAsync(int playlistId, int songId, int direction, string userId)
    {
        if (direction is not (-1 or 1))
        {
            return OpResult.Invalid("Hướng di chuyển không hợp lệ.");
        }

        var playlist = await _context.Playlists.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == playlistId);
        if (playlist is null)
        {
            return OpResult.NotFound("Không tìm thấy playlist.");
        }

        if (playlist.OwnerId != userId)
        {
            return OpResult.Forbidden();
        }

        var ordered = playlist.Items.OrderBy(i => i.Position).ToList();
        var index = ordered.FindIndex(i => i.SongId == songId);
        if (index < 0)
        {
            return OpResult.NotFound("Bài hát không có trong playlist.");
        }

        var target = index + direction;
        if (target < 0 || target >= ordered.Count)
        {
            return OpResult.Invalid(direction < 0 ? "Bài hát đã ở đầu playlist." : "Bài hát đã ở cuối playlist.");
        }

        (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Position = i + 1;
        }

        playlist.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();
        return OpResult.Ok("Đã đổi thứ tự.");
    }

    public async Task<string> NewShareCodeAsync()
    {
        while (true)
        {
            var code = ShareCode.Create();
            if (!await _context.Playlists.AnyAsync(p => p.ShareCode == code))
            {
                return code;
            }
        }
    }
}

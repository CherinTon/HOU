using System.Linq.Expressions;
using MelodyShare.Models;
using MelodyShare.ViewModels;

namespace MelodyShare.Services;

/// <summary>
/// Các phép chiếu dùng chung (EF Core dịch thành câu SELECT chỉ lấy cột cần thiết,
/// không nạp cả thực thể và không lộ tên file trên đĩa ra View).
/// </summary>
public static class Projections
{
    public static readonly Expression<Func<Song, SongCardViewModel>> SongCard = s => new SongCardViewModel
    {
        Id = s.Id,
        Title = s.Title,
        Artist = s.Artist,
        Album = s.Album,
        GenreId = s.GenreId,
        GenreName = s.Genre!.Name,
        GenreColor = s.Genre!.ColorHex,
        UploaderId = s.UploaderId,
        UploaderName = s.Uploader!.DisplayName,
        DurationSeconds = s.DurationSeconds,
        PlayCount = s.PlayCount,
        FavoriteCount = s.Favorites.Count,
        HasCover = s.CoverFileName != null,
        Status = s.Status,
        Visibility = s.Visibility,
        CreatedAt = s.CreatedAt
    };

    public static readonly Expression<Func<Playlist, PlaylistCardViewModel>> PlaylistCard = p => new PlaylistCardViewModel
    {
        Id = p.Id,
        Name = p.Name,
        Description = p.Description,
        OwnerId = p.OwnerId,
        OwnerName = p.Owner!.DisplayName,
        IsPublic = p.IsPublic,
        ShareCode = p.ShareCode,
        SongCount = p.Items.Count,
        TotalSeconds = p.Items.Sum(i => i.Song!.DurationSeconds),
        UpdatedAt = p.UpdatedAt,
        Colors = p.Items.OrderBy(i => i.Position).Take(4).Select(i => i.Song!.Genre!.ColorHex).ToList()
    };
}

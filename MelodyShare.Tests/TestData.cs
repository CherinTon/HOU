using MelodyShare.Data;
using MelodyShare.Models;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Tests;

/// <summary>Tạo DbContext dùng EF Core InMemory (mỗi test một database riêng) và dữ liệu mẫu.</summary>
internal static class TestData
{
    public const string Owner = "user-owner";
    public const string Other = "user-other";

    public static ApplicationDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("melody-" + Guid.NewGuid())
            .Options;
        var db = new ApplicationDbContext(options);
        db.Users.AddRange(
            new ApplicationUser { Id = Owner, UserName = "owner@test.vn", Email = "owner@test.vn", DisplayName = "Chủ playlist" },
            new ApplicationUser { Id = Other, UserName = "other@test.vn", Email = "other@test.vn", DisplayName = "Người khác" });
        db.Genres.Add(new Genre { Id = 1, Name = "Pop", ColorHex = "#ec4899" });
        db.SaveChanges();
        return db;
    }

    public static Song AddSong(ApplicationDbContext db, int id, string uploader = Other,
        SongStatus status = SongStatus.Approved, SongVisibility visibility = SongVisibility.Public)
    {
        var song = new Song
        {
            Id = id,
            Title = "Bài " + id,
            Artist = "Nghệ sĩ",
            GenreId = 1,
            UploaderId = uploader,
            AudioFileName = $"song-{id}.wav",
            OriginalFileName = $"song-{id}.wav",
            ContentType = "audio/wav",
            FileSize = 1000,
            DurationSeconds = 30,
            Status = status,
            Visibility = visibility,
            ShareToken = "tok" + id.ToString("D7"),
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };
        db.Songs.Add(song);
        db.SaveChanges();
        return song;
    }

    public static Playlist AddPlaylist(ApplicationDbContext db, int id, string owner = Owner, params int[] songIds)
    {
        var playlist = new Playlist
        {
            Id = id,
            Name = "Playlist " + id,
            OwnerId = owner,
            IsPublic = true,
            ShareCode = "code" + id.ToString("D6"),
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };
        var position = 1;
        foreach (var songId in songIds)
        {
            playlist.Items.Add(new PlaylistSong { SongId = songId, Position = position++, AddedAt = DateTime.Now });
        }

        db.Playlists.Add(playlist);
        db.SaveChanges();
        return playlist;
    }
}

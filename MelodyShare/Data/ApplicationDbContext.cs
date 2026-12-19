using MelodyShare.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Genre> Genres => Set<Genre>();

    public DbSet<Song> Songs => Set<Song>();

    public DbSet<Playlist> Playlists => Set<Playlist>();

    public DbSet<PlaylistSong> PlaylistSongs => Set<PlaylistSong>();

    public DbSet<Favorite> Favorites => Set<Favorite>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<PlayHistory> PlayHistories => Set<PlayHistory>();

    public DbSet<ContentReport> ContentReports => Set<ContentReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Genre>(entity =>
        {
            entity.HasIndex(g => g.Name).IsUnique();
            entity.Property(g => g.ColorHex).HasMaxLength(7);
        });

        builder.Entity<Song>(entity =>
        {
            entity.HasIndex(s => s.ShareToken).IsUnique();
            entity.HasIndex(s => new { s.Status, s.Visibility, s.CreatedAt });
            entity.HasIndex(s => s.Title);

            // Thể loại còn bài hát thì không xoá được (Restrict).
            entity.HasOne(s => s.Genre).WithMany(g => g.Songs)
                .HasForeignKey(s => s.GenreId).OnDelete(DeleteBehavior.Restrict);

            // Tài khoản không bị xoá cứng (chỉ khoá) nên các khoá ngoại tới người dùng dùng NoAction,
            // tránh lỗi "multiple cascade paths" của SQL Server.
            entity.HasOne(s => s.Uploader).WithMany(u => u.Songs)
                .HasForeignKey(s => s.UploaderId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(s => s.ModeratedBy).WithMany()
                .HasForeignKey(s => s.ModeratedById).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<Playlist>(entity =>
        {
            entity.HasIndex(p => p.ShareCode).IsUnique();
            entity.HasIndex(p => new { p.OwnerId, p.Name });
            entity.HasOne(p => p.Owner).WithMany(u => u.Playlists)
                .HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<PlaylistSong>(entity =>
        {
            entity.HasKey(ps => new { ps.PlaylistId, ps.SongId });
            entity.HasIndex(ps => new { ps.PlaylistId, ps.Position });
            // Xoá playlist hoặc xoá bài hát => tự xoá dòng trung gian.
            entity.HasOne(ps => ps.Playlist).WithMany(p => p.Items)
                .HasForeignKey(ps => ps.PlaylistId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(ps => ps.Song).WithMany(s => s.PlaylistItems)
                .HasForeignKey(ps => ps.SongId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Favorite>(entity =>
        {
            entity.HasKey(f => new { f.UserId, f.SongId });
            entity.HasOne(f => f.Song).WithMany(s => s.Favorites)
                .HasForeignKey(f => f.SongId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(f => f.User).WithMany()
                .HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<Comment>(entity =>
        {
            entity.HasIndex(c => new { c.SongId, c.CreatedAt });
            entity.HasOne(c => c.Song).WithMany(s => s.Comments)
                .HasForeignKey(c => c.SongId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(c => c.User).WithMany()
                .HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<PlayHistory>(entity =>
        {
            entity.HasIndex(p => p.PlayedAt);
            entity.HasIndex(p => new { p.UserId, p.PlayedAt });
            entity.HasOne(p => p.Song).WithMany(s => s.Plays)
                .HasForeignKey(p => p.SongId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(p => p.User).WithMany()
                .HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<ContentReport>(entity =>
        {
            entity.HasIndex(r => new { r.Status, r.CreatedAt });
            entity.HasOne(r => r.Song).WithMany(s => s.Reports)
                .HasForeignKey(r => r.SongId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(r => r.Reporter).WithMany()
                .HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(r => r.HandledBy).WithMany()
                .HasForeignKey(r => r.HandledById).OnDelete(DeleteBehavior.NoAction);
        });
    }
}

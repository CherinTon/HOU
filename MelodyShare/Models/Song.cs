using System.ComponentModel.DataAnnotations;

namespace MelodyShare.Models;

/// <summary>Bài hát do thành viên tải lên.</summary>
public class Song
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    [Display(Name = "Tên bài hát")]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(100)]
    [Display(Name = "Nghệ sĩ")]
    public string Artist { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Album")]
    public string? Album { get; set; }

    [Display(Name = "Thể loại")]
    public int GenreId { get; set; }

    public Genre? Genre { get; set; }

    [Required]
    public string UploaderId { get; set; } = string.Empty;

    public ApplicationUser? Uploader { get; set; }

    [StringLength(1000)]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [StringLength(4000)]
    [Display(Name = "Lời bài hát")]
    public string? Lyrics { get; set; }

    /// <summary>Tên file lưu trên máy chủ (GUID), không phải tên gốc người dùng đặt.</summary>
    [Required, StringLength(100)]
    public string AudioFileName { get; set; } = string.Empty;

    [StringLength(200)]
    public string? OriginalFileName { get; set; }

    [Required, StringLength(50)]
    public string ContentType { get; set; } = "audio/mpeg";

    public long FileSize { get; set; }

    [Display(Name = "Thời lượng")]
    public int DurationSeconds { get; set; }

    [StringLength(100)]
    public string? CoverFileName { get; set; }

    [Display(Name = "Chia sẻ")]
    public SongVisibility Visibility { get; set; } = SongVisibility.Public;

    [Display(Name = "Trạng thái")]
    public SongStatus Status { get; set; } = SongStatus.Pending;

    [StringLength(300)]
    [Display(Name = "Ghi chú kiểm duyệt")]
    public string? ModerationNote { get; set; }

    public string? ModeratedById { get; set; }

    public ApplicationUser? ModeratedBy { get; set; }

    public DateTime? ModeratedAt { get; set; }

    /// <summary>Mã ngắn dùng trong link chia sẻ /s/{ShareToken}.</summary>
    [Required, StringLength(16)]
    public string ShareToken { get; set; } = string.Empty;

    [Display(Name = "Lượt nghe")]
    public int PlayCount { get; set; }

    [Display(Name = "Lượt chia sẻ")]
    public int ShareCount { get; set; }

    [Display(Name = "Ngày đăng")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();

    public ICollection<PlaylistSong> PlaylistItems { get; set; } = new List<PlaylistSong>();

    public ICollection<Comment> Comments { get; set; } = new List<Comment>();

    public ICollection<ContentReport> Reports { get; set; } = new List<ContentReport>();

    public ICollection<PlayHistory> Plays { get; set; } = new List<PlayHistory>();
}

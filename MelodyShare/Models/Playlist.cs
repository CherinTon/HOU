using System.ComponentModel.DataAnnotations;

namespace MelodyShare.Models;

/// <summary>Danh sách phát của một thành viên.</summary>
public class Playlist
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên playlist.")]
    [StringLength(100, ErrorMessage = "Tên playlist tối đa 100 ký tự.")]
    [Display(Name = "Tên playlist")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Mô tả tối đa 500 ký tự.")]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [Required]
    public string OwnerId { get; set; } = string.Empty;

    public ApplicationUser? Owner { get; set; }

    /// <summary>Công khai: hiện ở trang khám phá playlist. Riêng tư: chỉ chủ sở hữu và người có link.</summary>
    [Display(Name = "Công khai")]
    public bool IsPublic { get; set; } = true;

    /// <summary>Mã ngắn dùng trong link chia sẻ /p/{ShareCode}.</summary>
    [Required, StringLength(16)]
    public string ShareCode { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public ICollection<PlaylistSong> Items { get; set; } = new List<PlaylistSong>();
}

/// <summary>Bảng trung gian N-N giữa playlist và bài hát, có thứ tự phát.</summary>
public class PlaylistSong
{
    public int PlaylistId { get; set; }

    public Playlist? Playlist { get; set; }

    public int SongId { get; set; }

    public Song? Song { get; set; }

    /// <summary>Thứ tự trong playlist, bắt đầu từ 1.</summary>
    public int Position { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.Now;
}

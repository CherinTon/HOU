using System.ComponentModel.DataAnnotations;

namespace MelodyShare.Models;

/// <summary>Bài hát được thành viên đánh dấu yêu thích (khoá chính kép UserId + SongId).</summary>
public class Favorite
{
    public string UserId { get; set; } = string.Empty;

    public ApplicationUser? User { get; set; }

    public int SongId { get; set; }

    public Song? Song { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Bình luận dưới một bài hát.</summary>
public class Comment
{
    public int Id { get; set; }

    public int SongId { get; set; }

    public Song? Song { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public ApplicationUser? User { get; set; }

    [Required, StringLength(500)]
    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>Bị kiểm duyệt viên ẩn.</summary>
    public bool IsHidden { get; set; }
}

/// <summary>Một lượt nghe (dùng cho thống kê theo ngày, theo thể loại và lịch sử nghe).</summary>
public class PlayHistory
{
    public long Id { get; set; }

    public int SongId { get; set; }

    public Song? Song { get; set; }

    /// <summary>Null nếu khách chưa đăng nhập nghe.</summary>
    public string? UserId { get; set; }

    public ApplicationUser? User { get; set; }

    public DateTime PlayedAt { get; set; } = DateTime.Now;
}

/// <summary>Báo cáo vi phạm nội dung do thành viên gửi.</summary>
public class ContentReport
{
    public int Id { get; set; }

    public int SongId { get; set; }

    public Song? Song { get; set; }

    [Required]
    public string ReporterId { get; set; } = string.Empty;

    public ApplicationUser? Reporter { get; set; }

    [Display(Name = "Lý do")]
    public ReportReason Reason { get; set; }

    [StringLength(500)]
    [Display(Name = "Chi tiết")]
    public string? Details { get; set; }

    [Display(Name = "Trạng thái")]
    public ReportStatus Status { get; set; } = ReportStatus.Open;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public string? HandledById { get; set; }

    public ApplicationUser? HandledBy { get; set; }

    public DateTime? HandledAt { get; set; }

    [StringLength(300)]
    public string? HandlerNote { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace MelodyShare.Models;

/// <summary>Phạm vi chia sẻ bài hát do người đăng chọn.</summary>
public enum SongVisibility
{
    /// <summary>Công khai: hiện ở trang khám phá, tìm kiếm.</summary>
    [Display(Name = "Công khai")]
    Public = 1,

    /// <summary>Không liệt kê: chỉ ai có link chia sẻ mới nghe được.</summary>
    [Display(Name = "Chỉ người có link")]
    Unlisted = 2,

    /// <summary>Riêng tư: chỉ người đăng (và ban quản trị) nghe được.</summary>
    [Display(Name = "Riêng tư")]
    Private = 3
}

/// <summary>Trạng thái kiểm duyệt nội dung.</summary>
public enum SongStatus
{
    [Display(Name = "Chờ duyệt")]
    Pending = 1,

    [Display(Name = "Đã duyệt")]
    Approved = 2,

    [Display(Name = "Bị từ chối")]
    Rejected = 3,

    [Display(Name = "Đã ẩn")]
    Hidden = 4
}

/// <summary>Lý do báo cáo vi phạm.</summary>
public enum ReportReason
{
    [Display(Name = "Vi phạm bản quyền")]
    Copyright = 1,

    [Display(Name = "Nội dung không phù hợp")]
    Inappropriate = 2,

    [Display(Name = "Spam / quảng cáo")]
    Spam = 3,

    [Display(Name = "Lỗi file / sai thông tin")]
    BrokenFile = 4,

    [Display(Name = "Lý do khác")]
    Other = 5
}

/// <summary>Trạng thái xử lý báo cáo vi phạm.</summary>
public enum ReportStatus
{
    [Display(Name = "Chờ xử lý")]
    Open = 1,

    [Display(Name = "Đã xử lý")]
    Resolved = 2,

    [Display(Name = "Bỏ qua")]
    Dismissed = 3
}

/// <summary>Cách sắp xếp danh sách bài hát.</summary>
public enum SongSort
{
    [Display(Name = "Mới nhất")]
    Newest = 1,

    [Display(Name = "Nghe nhiều nhất")]
    MostPlayed = 2,

    [Display(Name = "Yêu thích nhiều nhất")]
    MostLiked = 3,

    [Display(Name = "Tên A → Z")]
    Title = 4
}

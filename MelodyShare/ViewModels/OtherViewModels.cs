using System.ComponentModel.DataAnnotations;
using MelodyShare.Models;

namespace MelodyShare.ViewModels;

// ===================== Tài khoản =====================

public class LoginViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Ghi nhớ đăng nhập")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập tên hiển thị.")]
    [StringLength(100, ErrorMessage = "Tên hiển thị tối đa 100 ký tự.")]
    [Display(Name = "Tên hiển thị")]
    public string DisplayName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
    [Display(Name = "Nhập lại mật khẩu")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ProfileViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập tên hiển thị.")]
    [StringLength(100, ErrorMessage = "Tên hiển thị tối đa 100 ký tự.")]
    [Display(Name = "Tên hiển thị")]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Giới thiệu tối đa 300 ký tự.")]
    [Display(Name = "Giới thiệu bản thân")]
    public string? Bio { get; set; }

    public string Email { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public DateTime JoinedOn { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu hiện tại")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu mới")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
    [Display(Name = "Nhập lại mật khẩu mới")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ProfilePageViewModel
{
    public ProfileViewModel Profile { get; set; } = new();

    public ChangePasswordViewModel Password { get; set; } = new();

    public int SongCount { get; set; }

    public int PlaylistCount { get; set; }

    public int FavoriteCount { get; set; }

    public int TotalPlays { get; set; }
}

/// <summary>Trang hồ sơ công khai của một thành viên.</summary>
public class MemberPageViewModel
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Bio { get; set; }

    public DateTime JoinedOn { get; set; }

    public int TotalPlays { get; set; }

    public IReadOnlyList<SongCardViewModel> Songs { get; set; } = Array.Empty<SongCardViewModel>();

    public IReadOnlyList<PlaylistCardViewModel> Playlists { get; set; } = Array.Empty<PlaylistCardViewModel>();
}

// ===================== Playlist =====================

public class PlaylistFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên playlist.")]
    [StringLength(100, ErrorMessage = "Tên playlist tối đa 100 ký tự.")]
    [Display(Name = "Tên playlist")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Mô tả tối đa 500 ký tự.")]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [Display(Name = "Công khai (hiện ở trang Khám phá playlist)")]
    public bool IsPublic { get; set; } = true;
}

public class PlaylistCardViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string OwnerId { get; set; } = string.Empty;

    public string OwnerName { get; set; } = string.Empty;

    public bool IsPublic { get; set; }

    public string ShareCode { get; set; } = string.Empty;

    public int SongCount { get; set; }

    public int TotalSeconds { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>Màu của tối đa 4 bài đầu, để vẽ ảnh bìa ghép.</summary>
    public IReadOnlyList<string> Colors { get; set; } = Array.Empty<string>();
}

public class PlaylistDetailsViewModel
{
    public PlaylistCardViewModel Info { get; set; } = new();

    public bool IsOwner { get; set; }

    public bool ViaShareLink { get; set; }

    public IReadOnlyList<SongCardViewModel> Songs { get; set; } = Array.Empty<SongCardViewModel>();

    /// <summary>Số bài trong playlist hiện không nghe được (bị ẩn / riêng tư) nên không hiển thị.</summary>
    public int HiddenCount { get; set; }
}

// ===================== Trang chủ =====================

public class HomeCounters
{
    public int Songs { get; set; }

    public int Members { get; set; }

    public int Playlists { get; set; }

    public int Plays { get; set; }
}

public class GenreChipViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string ColorHex { get; set; } = string.Empty;

    public int SongCount { get; set; }
}

public class HomeViewModel
{
    public HomeCounters Counters { get; set; } = new();

    public IReadOnlyList<SongCardViewModel> Trending { get; set; } = Array.Empty<SongCardViewModel>();

    public IReadOnlyList<SongCardViewModel> Newest { get; set; } = Array.Empty<SongCardViewModel>();

    public IReadOnlyList<PlaylistCardViewModel> Playlists { get; set; } = Array.Empty<PlaylistCardViewModel>();

    public IReadOnlyList<GenreChipViewModel> Genres { get; set; } = Array.Empty<GenreChipViewModel>();

    public IReadOnlyList<SongCardViewModel> RecentlyPlayed { get; set; } = Array.Empty<SongCardViewModel>();

    public DateTime GeneratedAt { get; set; }
}

// ===================== Quản trị nội dung =====================

public class ModerationItemViewModel
{
    public SongCardViewModel Song { get; set; } = new();

    public string? ModerationNote { get; set; }

    public int OpenReports { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;

    public long FileSize { get; set; }
}

public class ReportRowViewModel
{
    public int Id { get; set; }

    public int SongId { get; set; }

    public string SongTitle { get; set; } = string.Empty;

    public string SongArtist { get; set; } = string.Empty;

    public SongStatus SongStatus { get; set; }

    public string ReporterName { get; set; } = string.Empty;

    public ReportReason Reason { get; set; }

    public string? Details { get; set; }

    public ReportStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }

    public string? HandledByName { get; set; }

    public DateTime? HandledAt { get; set; }

    public string? HandlerNote { get; set; }
}

public class ModerationPageViewModel
{
    public string Tab { get; set; } = "pending";

    public int PendingCount { get; set; }

    public int OpenReportCount { get; set; }

    public int HiddenCount { get; set; }

    public IReadOnlyList<ModerationItemViewModel> Songs { get; set; } = Array.Empty<ModerationItemViewModel>();

    public IReadOnlyList<ReportRowViewModel> Reports { get; set; } = Array.Empty<ReportRowViewModel>();
}

public class GenreRowViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string ColorHex { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public int SongCount { get; set; }

    public int PlayCount { get; set; }
}

public class UserRowViewModel
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public bool IsLocked { get; set; }

    public DateTime JoinedOn { get; set; }

    public int SongCount { get; set; }

    public int PlaylistCount { get; set; }
}

// ===================== Thống kê =====================

public class StatisticsViewModel
{
    public int TotalSongs { get; set; }

    public int ApprovedSongs { get; set; }

    public int PendingSongs { get; set; }

    public int TotalPlays { get; set; }

    public int PlaysLast7Days { get; set; }

    public int Members { get; set; }

    public int NewMembers30Days { get; set; }

    public int Playlists { get; set; }

    public int Favorites { get; set; }

    public int OpenReports { get; set; }

    public long StorageBytes { get; set; }

    public IReadOnlyList<SongCardViewModel> TopSongs { get; set; } = Array.Empty<SongCardViewModel>();

    public IReadOnlyList<TopUploaderViewModel> TopUploaders { get; set; } = Array.Empty<TopUploaderViewModel>();

    public DateTime GeneratedAt { get; set; }
}

public class TopUploaderViewModel
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int SongCount { get; set; }

    public int Plays { get; set; }

    public int Favorites { get; set; }
}

/// <summary>Dữ liệu biểu đồ trả về dạng JSON cho Chart.js.</summary>
public class ChartDataViewModel
{
    public IReadOnlyList<string> DayLabels { get; set; } = Array.Empty<string>();

    public IReadOnlyList<int> DayPlays { get; set; } = Array.Empty<int>();

    public IReadOnlyList<string> GenreLabels { get; set; } = Array.Empty<string>();

    public IReadOnlyList<int> GenrePlays { get; set; } = Array.Empty<int>();

    public IReadOnlyList<string> GenreColors { get; set; } = Array.Empty<string>();

    public IReadOnlyList<string> MonthLabels { get; set; } = Array.Empty<string>();

    public IReadOnlyList<int> MonthUploads { get; set; } = Array.Empty<int>();

    public IReadOnlyList<string> TopLabels { get; set; } = Array.Empty<string>();

    public IReadOnlyList<int> TopPlays { get; set; } = Array.Empty<int>();

    public string GeneratedAt { get; set; } = string.Empty;
}

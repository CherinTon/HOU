using System.ComponentModel.DataAnnotations;
using MelodyShare.Models;

namespace MelodyShare.ViewModels;

/// <summary>Thẻ bài hát hiển thị trong danh sách (không chứa dữ liệu nhạy cảm như tên file trên đĩa).</summary>
public class SongCardViewModel
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Artist { get; set; } = string.Empty;

    public string? Album { get; set; }

    public int GenreId { get; set; }

    public string GenreName { get; set; } = string.Empty;

    public string GenreColor { get; set; } = "#7c3aed";

    public string UploaderId { get; set; } = string.Empty;

    public string UploaderName { get; set; } = string.Empty;

    public int DurationSeconds { get; set; }

    public int PlayCount { get; set; }

    public int FavoriteCount { get; set; }

    public bool HasCover { get; set; }

    public SongStatus Status { get; set; }

    public SongVisibility Visibility { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Người đang xem đã yêu thích bài này chưa (gán sau khi truy vấn).</summary>
    public bool IsFavorite { get; set; }
}

/// <summary>Điều kiện lọc / tìm kiếm bài hát.</summary>
public class SongQuery
{
    public string? Keyword { get; set; }

    public int? GenreId { get; set; }

    public SongSort Sort { get; set; } = SongSort.Newest;

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 12;
}

/// <summary>Kết quả có phân trang.</summary>
public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();

    public int Page { get; init; }

    public int PageSize { get; init; }

    public int TotalCount { get; init; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;

    public int LastIndex => Math.Min(Page * PageSize, TotalCount);
}

/// <summary>Form tải nhạc lên.</summary>
public class SongUploadViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập tên bài hát.")]
    [StringLength(150, ErrorMessage = "Tên bài hát tối đa 150 ký tự.")]
    [Display(Name = "Tên bài hát")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên nghệ sĩ.")]
    [StringLength(100, ErrorMessage = "Tên nghệ sĩ tối đa 100 ký tự.")]
    [Display(Name = "Nghệ sĩ / ban nhạc")]
    public string Artist { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Tên album tối đa 100 ký tự.")]
    [Display(Name = "Album")]
    public string? Album { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn thể loại.")]
    [Display(Name = "Thể loại")]
    public int? GenreId { get; set; }

    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự.")]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [StringLength(4000, ErrorMessage = "Lời bài hát tối đa 4000 ký tự.")]
    [Display(Name = "Lời bài hát")]
    public string? Lyrics { get; set; }

    [Display(Name = "Phạm vi chia sẻ")]
    public SongVisibility Visibility { get; set; } = SongVisibility.Public;

    [Display(Name = "File nhạc")]
    public IFormFile? AudioFile { get; set; }

    [Display(Name = "Ảnh bìa (không bắt buộc)")]
    public IFormFile? CoverFile { get; set; }

    /// <summary>Thời lượng do trình duyệt đo khi chọn file (server giới hạn 0 - 3600 giây).</summary>
    [Range(0, 3600)]
    public int DurationSeconds { get; set; }
}

/// <summary>Form sửa thông tin bài hát (không đổi file nhạc).</summary>
public class SongEditViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên bài hát.")]
    [StringLength(150, ErrorMessage = "Tên bài hát tối đa 150 ký tự.")]
    [Display(Name = "Tên bài hát")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên nghệ sĩ.")]
    [StringLength(100, ErrorMessage = "Tên nghệ sĩ tối đa 100 ký tự.")]
    [Display(Name = "Nghệ sĩ / ban nhạc")]
    public string Artist { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Tên album tối đa 100 ký tự.")]
    [Display(Name = "Album")]
    public string? Album { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn thể loại.")]
    [Display(Name = "Thể loại")]
    public int? GenreId { get; set; }

    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự.")]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [StringLength(4000, ErrorMessage = "Lời bài hát tối đa 4000 ký tự.")]
    [Display(Name = "Lời bài hát")]
    public string? Lyrics { get; set; }

    [Display(Name = "Phạm vi chia sẻ")]
    public SongVisibility Visibility { get; set; } = SongVisibility.Public;

    [Display(Name = "Đổi ảnh bìa")]
    public IFormFile? CoverFile { get; set; }

    [Display(Name = "Xoá ảnh bìa hiện tại")]
    public bool RemoveCover { get; set; }

    public bool HasCover { get; set; }

    public SongStatus Status { get; set; }
}

/// <summary>Dữ liệu trang chi tiết bài hát.</summary>
public class SongDetailsViewModel
{
    public SongCardViewModel Card { get; set; } = new();

    public string? Description { get; set; }

    public string? Lyrics { get; set; }

    public string ShareToken { get; set; } = string.Empty;

    public int ShareCount { get; set; }

    public string? ModerationNote { get; set; }

    public bool CanEdit { get; set; }

    public bool CanModerate { get; set; }

    public bool IsAuthenticated { get; set; }

    public int CommentCount { get; set; }

    public int PlaylistCount { get; set; }

    public IReadOnlyList<SongCardViewModel> Related { get; set; } = Array.Empty<SongCardViewModel>();
}

/// <summary>Một bình luận để hiển thị.</summary>
public class CommentViewModel
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public bool IsHidden { get; set; }
}

public class CommentListViewModel
{
    public int SongId { get; set; }

    public bool CanModerate { get; set; }

    public bool IsAuthenticated { get; set; }

    public IReadOnlyList<CommentViewModel> Items { get; set; } = Array.Empty<CommentViewModel>();
}

using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using MelodyShare.Models;
using MelodyShare.ViewModels;

namespace MelodyShare.Extensions;

/// <summary>Các hàm định dạng hiển thị dùng trong View.</summary>
public static class DisplayExtensions
{
    private static readonly CultureInfo Vi = new("vi-VN");

    /// <summary>Lấy tên hiển thị từ [Display(Name = ...)] của enum.</summary>
    public static string DisplayName(this Enum value)
    {
        var member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
        return member?.GetCustomAttribute<DisplayAttribute>()?.Name ?? value.ToString();
    }

    /// <summary>Định dạng thời lượng 245 -> "4:05".</summary>
    public static string ToDuration(this int seconds) =>
        seconds <= 0 ? "--:--" : seconds >= 3600
            ? $"{seconds / 3600}:{seconds % 3600 / 60:00}:{seconds % 60:00}"
            : $"{seconds / 60}:{seconds % 60:00}";

    /// <summary>Số có phân cách hàng nghìn kiểu Việt Nam: 12.345.</summary>
    public static string ToVnNumber(this int value) => value.ToString("N0", Vi);

    /// <summary>Số gọn: 1.250 -> "1,3K".</summary>
    public static string ToCompact(this int value) => value switch
    {
        >= 1_000_000 => (value / 1_000_000d).ToString("0.#", Vi) + "M",
        >= 1_000 => (value / 1_000d).ToString("0.#", Vi) + "K",
        _ => value.ToString(Vi)
    };

    public static string ToFileSize(this long bytes) => bytes switch
    {
        >= 1024L * 1024 * 1024 => (bytes / 1024d / 1024 / 1024).ToString("0.##", Vi) + " GB",
        >= 1024L * 1024 => (bytes / 1024d / 1024).ToString("0.#", Vi) + " MB",
        >= 1024 => (bytes / 1024d).ToString("0", Vi) + " KB",
        _ => bytes + " B"
    };

    /// <summary>"vừa xong", "5 phút trước", "3 ngày trước"...</summary>
    public static string ToRelative(this DateTime time)
    {
        var span = DateTime.Now - time;
        if (span.TotalMinutes < 1) return "vừa xong";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes} phút trước";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours} giờ trước";
        if (span.TotalDays < 30) return $"{(int)span.TotalDays} ngày trước";
        return time.ToString("dd/MM/yyyy");
    }

    public static string StatusBadge(this SongStatus status) => status switch
    {
        SongStatus.Approved => "badge-soft-success",
        SongStatus.Pending => "badge-soft-warning",
        SongStatus.Rejected => "badge-soft-danger",
        _ => "badge-soft-muted"
    };

    public static string VisibilityIcon(this SongVisibility visibility) => visibility switch
    {
        SongVisibility.Public => "bi-globe2",
        SongVisibility.Unlisted => "bi-link-45deg",
        _ => "bi-lock"
    };

    /// <summary>Chữ cái đầu để làm avatar: "Minh Anh" -> "MA".</summary>
    public static string Initials(this string? name)
    {
        var parts = (name ?? "?").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[^2][..1] + parts[^1][..1]).ToUpperInvariant()
        };
    }

    /// <summary>Màu gradient ổn định theo chuỗi (dùng cho ảnh bìa tự sinh).</summary>
    public static string HueOf(this string? text)
    {
        var hash = 0;
        foreach (var c in text ?? string.Empty) hash = (hash * 31 + c) & 0x7fffffff;
        return (hash % 360).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Dữ liệu JSON cho trình phát, đặt trong thuộc tính data-song.
    /// Trả về string (không phải IHtmlContent) để Razor tự encode dấu nháy => an toàn XSS.
    /// </summary>
    public static string ToPlayerJson(this SongCardViewModel s, string? token = null) =>
        JsonSerializer.Serialize(new
        {
            id = s.Id,
            title = s.Title,
            artist = s.Artist,
            src = "/Songs/Stream/" + s.Id + (token is null ? "" : "?t=" + token),
            cover = s.HasCover ? "/Songs/Cover/" + s.Id : null,
            color = s.GenreColor,
            hue = s.Title.HueOf(),
            initials = s.Title.Initials(),
            url = token is null ? "/Songs/Details/" + s.Id : "/s/" + token,
            fav = s.IsFavorite,
            token
        });

    public static string? UserId(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier);

    public static bool IsStaff(this ClaimsPrincipal user) => user.IsInRole(AppRoles.Admin) || user.IsInRole(AppRoles.Moderator);
}

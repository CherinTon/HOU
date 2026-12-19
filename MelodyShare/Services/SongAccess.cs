using MelodyShare.Models;

namespace MelodyShare.Services;

/// <summary>
/// Quy tắc phân quyền trên từng bài hát (phân quyền theo bản ghi, bổ sung cho [Authorize] theo vai trò):
/// <list type="bullet">
/// <item>Ban quản trị (Admin, Moderator) và người đăng: luôn nghe / xem được.</item>
/// <item>Bài chưa duyệt, bị từ chối hoặc bị ẩn: chỉ người đăng và ban quản trị.</item>
/// <item>Công khai + đã duyệt: mọi người, kể cả khách chưa đăng nhập.</item>
/// <item>"Chỉ người có link": phải truy cập bằng đúng mã chia sẻ.</item>
/// <item>Riêng tư: chỉ người đăng.</item>
/// </list>
/// </summary>
public static class SongAccess
{
    public static bool CanListen(SongStatus status, SongVisibility visibility, string uploaderId,
        string? viewerId, bool isStaff, bool hasShareToken = false)
    {
        if (isStaff || IsOwner(uploaderId, viewerId))
        {
            return true;
        }

        if (status != SongStatus.Approved)
        {
            return false;
        }

        return visibility switch
        {
            SongVisibility.Public => true,
            SongVisibility.Unlisted => hasShareToken,
            _ => false
        };
    }

    public static bool CanListen(Song song, string? viewerId, bool isStaff, bool hasShareToken = false) =>
        CanListen(song.Status, song.Visibility, song.UploaderId, viewerId, isStaff, hasShareToken);

    /// <summary>Sửa thông tin / xoá bài: người đăng hoặc ban quản trị.</summary>
    public static bool CanEdit(string uploaderId, string? viewerId, bool isStaff) =>
        isStaff || IsOwner(uploaderId, viewerId);

    /// <summary>Hiện ở trang khám phá, tìm kiếm, trang chủ: chỉ bài công khai đã duyệt.</summary>
    public static bool IsDiscoverable(SongStatus status, SongVisibility visibility) =>
        status == SongStatus.Approved && visibility == SongVisibility.Public;

    /// <summary>Có thể thêm vào playlist / yêu thích mà không cần mã chia sẻ.</summary>
    public static bool CanCollect(SongStatus status, SongVisibility visibility, string uploaderId, string? viewerId) =>
        IsOwner(uploaderId, viewerId) || IsDiscoverable(status, visibility);

    private static bool IsOwner(string uploaderId, string? viewerId) =>
        !string.IsNullOrEmpty(viewerId) && uploaderId == viewerId;
}

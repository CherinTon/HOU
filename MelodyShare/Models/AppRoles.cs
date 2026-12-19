namespace MelodyShare.Models;

/// <summary>Tên các vai trò trong hệ thống.</summary>
public static class AppRoles
{
    /// <summary>Quản trị viên: toàn quyền, quản lý tài khoản và thống kê.</summary>
    public const string Admin = "Admin";

    /// <summary>Kiểm duyệt viên: duyệt bài hát, xử lý báo cáo vi phạm, quản lý thể loại.</summary>
    public const string Moderator = "Moderator";

    /// <summary>Thành viên: tải nhạc lên, tạo playlist, yêu thích, chia sẻ, bình luận.</summary>
    public const string Member = "Member";

    /// <summary>Dùng cho [Authorize(Roles = ...)]: ban quản trị nội dung.</summary>
    public const string Staff = Admin + "," + Moderator;

    public static readonly string[] All = { Admin, Moderator, Member };

    public static string DisplayName(string? role) => role switch
    {
        Admin => "Quản trị viên",
        Moderator => "Kiểm duyệt viên",
        Member => "Thành viên",
        _ => role ?? string.Empty
    };
}

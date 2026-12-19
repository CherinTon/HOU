using MelodyShare.Models;
using MelodyShare.Services;

namespace MelodyShare.Tests;

/// <summary>Ma trận quyền nghe bài hát theo trạng thái kiểm duyệt, phạm vi chia sẻ và vai trò.</summary>
public class SongAccessTests
{
    private const string Uploader = "u1";

    [Theory]
    // trạng thái,           phạm vi,                  người xem, staff, có token, kết quả
    [InlineData(SongStatus.Approved, SongVisibility.Public,   null,  false, false, true)]
    [InlineData(SongStatus.Approved, SongVisibility.Unlisted, null,  false, false, false)]
    [InlineData(SongStatus.Approved, SongVisibility.Unlisted, null,  false, true,  true)]
    [InlineData(SongStatus.Approved, SongVisibility.Private,  "u2",  false, true,  false)]
    [InlineData(SongStatus.Pending,  SongVisibility.Public,   "u2",  false, false, false)]
    [InlineData(SongStatus.Hidden,   SongVisibility.Public,   null,  false, true,  false)]
    [InlineData(SongStatus.Rejected, SongVisibility.Public,   "u2",  false, false, false)]
    [InlineData(SongStatus.Pending,  SongVisibility.Private,  "u1",  false, false, true)]   // người đăng luôn nghe được
    [InlineData(SongStatus.Hidden,   SongVisibility.Private,  "mod", true,  false, true)]   // ban kiểm duyệt nghe được mọi bài
    public void CanListen_theo_ma_tran(SongStatus status, SongVisibility visibility, string? viewer, bool staff, bool token, bool expected)
    {
        Assert.Equal(expected, SongAccess.CanListen(status, visibility, Uploader, viewer, staff, token));
    }

    [Fact]
    public void Chi_bai_cong_khai_da_duyet_moi_hien_o_kham_pha()
    {
        Assert.True(SongAccess.IsDiscoverable(SongStatus.Approved, SongVisibility.Public));
        Assert.False(SongAccess.IsDiscoverable(SongStatus.Approved, SongVisibility.Unlisted));
        Assert.False(SongAccess.IsDiscoverable(SongStatus.Pending, SongVisibility.Public));
    }

    [Fact]
    public void Quyen_sua_chi_danh_cho_nguoi_dang_va_ban_quan_tri()
    {
        Assert.True(SongAccess.CanEdit(Uploader, Uploader, false));
        Assert.True(SongAccess.CanEdit(Uploader, "admin", true));
        Assert.False(SongAccess.CanEdit(Uploader, "u2", false));
        Assert.False(SongAccess.CanEdit(Uploader, null, false));
    }
}

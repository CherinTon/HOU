using MelodyShare.Models;
using MelodyShare.Services;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Tests;

public class PlaylistServiceTests
{
    [Fact]
    public async Task Them_bai_vao_playlist_va_chan_trung_lap()
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1);
        TestData.AddPlaylist(db, 10);
        var service = new PlaylistService(db);

        var first = await service.AddSongAsync(10, 1, TestData.Owner);
        var again = await service.AddSongAsync(10, 1, TestData.Owner);

        Assert.True(first.Succeeded);
        Assert.Equal(OpStatus.Invalid, again.Status);
        Assert.Equal(1, await db.PlaylistSongs.CountAsync(i => i.PlaylistId == 10));
    }

    [Fact]
    public async Task Khong_duoc_sua_playlist_cua_nguoi_khac()
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1);
        TestData.AddPlaylist(db, 10);
        var result = await new PlaylistService(db).AddSongAsync(10, 1, TestData.Other);
        Assert.Equal(OpStatus.Forbidden, result.Status);
    }

    [Theory]
    [InlineData(SongStatus.Pending, SongVisibility.Public)]
    [InlineData(SongStatus.Approved, SongVisibility.Private)]
    [InlineData(SongStatus.Hidden, SongVisibility.Public)]
    public async Task Khong_them_duoc_bai_chua_cong_khai_cua_nguoi_khac(SongStatus status, SongVisibility visibility)
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1, TestData.Other, status, visibility);
        TestData.AddPlaylist(db, 10);
        var result = await new PlaylistService(db).AddSongAsync(10, 1, TestData.Owner);
        Assert.Equal(OpStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task Doi_thu_tu_bai_hat()
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1);
        TestData.AddSong(db, 2);
        TestData.AddSong(db, 3);
        TestData.AddPlaylist(db, 10, TestData.Owner, 1, 2, 3);
        var service = new PlaylistService(db);

        Assert.True((await service.MoveAsync(10, 3, -1, TestData.Owner)).Succeeded);
        var order = await db.PlaylistSongs.Where(i => i.PlaylistId == 10).OrderBy(i => i.Position).Select(i => i.SongId).ToListAsync();
        Assert.Equal(new[] { 1, 3, 2 }, order);

        var top = await service.MoveAsync(10, 1, -1, TestData.Owner);
        Assert.Equal(OpStatus.Invalid, top.Status);
    }

    [Fact]
    public async Task Xoa_bai_thi_danh_so_lai_vi_tri()
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1);
        TestData.AddSong(db, 2);
        TestData.AddSong(db, 3);
        TestData.AddPlaylist(db, 10, TestData.Owner, 1, 2, 3);

        var result = await new PlaylistService(db).RemoveSongAsync(10, 1, TestData.Owner);

        Assert.True(result.Succeeded);
        var positions = await db.PlaylistSongs.Where(i => i.PlaylistId == 10).OrderBy(i => i.Position).Select(i => i.Position).ToListAsync();
        Assert.Equal(new[] { 1, 2 }, positions);
    }

    [Fact]
    public async Task Ma_chia_se_moi_la_duy_nhat_va_hop_le()
    {
        using var db = TestData.NewContext();
        var service = new PlaylistService(db);
        var codes = new HashSet<string>();
        for (var i = 0; i < 50; i++)
        {
            codes.Add(await service.NewShareCodeAsync());
        }

        Assert.Equal(50, codes.Count);
        Assert.All(codes, c => Assert.True(ShareCode.LooksValid(c)));
    }
}

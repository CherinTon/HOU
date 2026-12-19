using MelodyShare.Models;
using MelodyShare.Services;
using MelodyShare.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MelodyShare.Tests;

public class MusicServiceTests
{
    [Fact]
    public async Task Bat_tat_yeu_thich_va_dem_dung()
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1);
        var service = new MusicService(db);

        var on = await service.ToggleFavoriteAsync(TestData.Owner, 1);
        Assert.True(on.Succeeded);
        Assert.True(on.IsFavorite);
        Assert.Equal(1, on.Count);

        var off = await service.ToggleFavoriteAsync(TestData.Owner, 1);
        Assert.False(off.IsFavorite);
        Assert.Equal(0, off.Count);
    }

    [Fact]
    public async Task Khong_yeu_thich_duoc_bai_dang_cho_duyet_cua_nguoi_khac()
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1, TestData.Other, SongStatus.Pending);
        var result = await new MusicService(db).ToggleFavoriteAsync(TestData.Owner, 1);
        Assert.False(result.Succeeded);
        Assert.Equal(0, await db.Favorites.CountAsync());
    }

    [Fact]
    public async Task Ghi_nhan_luot_nghe_tang_bo_dem_va_luu_lich_su()
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1);
        var service = new MusicService(db);

        await service.RecordPlayAsync(1, TestData.Owner);
        await service.RecordPlayAsync(1, null);   // khách chưa đăng nhập

        Assert.Equal(2, (await db.Songs.FindAsync(1))!.PlayCount);
        Assert.Equal(2, await db.PlayHistories.CountAsync(p => p.SongId == 1));
    }

    [Fact]
    public async Task Tim_kiem_chi_tra_bai_cong_khai_da_duyet_va_phan_trang()
    {
        using var db = TestData.NewContext();
        for (var i = 1; i <= 15; i++)
        {
            TestData.AddSong(db, i);
        }

        TestData.AddSong(db, 16, status: SongStatus.Pending);
        TestData.AddSong(db, 17, visibility: SongVisibility.Private);
        var service = new MusicService(db);

        var page2 = await service.SearchAsync(new SongQuery { Page = 2, PageSize = 10 }, null);

        Assert.Equal(15, page2.TotalCount);
        Assert.Equal(2, page2.TotalPages);
        Assert.Equal(5, page2.Items.Count);
        Assert.DoesNotContain(page2.Items, s => s.Id is 16 or 17);
    }

    [Fact]
    public async Task Tim_theo_tu_khoa()
    {
        using var db = TestData.NewContext();
        TestData.AddSong(db, 1).Title = "Nắng sớm";
        TestData.AddSong(db, 2).Title = "Mưa chiều";
        await db.SaveChangesAsync();

        var result = await new MusicService(db).SearchAsync(new SongQuery { Keyword = "Mưa" }, null);

        Assert.Single(result.Items);
        Assert.Equal(2, result.Items[0].Id);
    }
}

using MelodyShare.Controllers;
using MelodyShare.Extensions;
using MelodyShare.Services;
using Microsoft.Extensions.Caching.Memory;

namespace MelodyShare.Tests;

public class HelperTests
{
    [Fact]
    public void ShareCode_tao_ma_dung_do_dai_va_khong_co_ky_tu_de_nham()
    {
        var code = ShareCode.Create(12);
        Assert.Equal(12, code.Length);
        Assert.DoesNotContain(code, c => "0O1lI".Contains(c));
        Assert.True(ShareCode.LooksValid(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("../../etc")]
    [InlineData("abcdef<script>")]
    public void ShareCode_tu_choi_ma_khong_hop_le(string? code)
    {
        Assert.False(ShareCode.LooksValid(code));
    }

    [Theory]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("Nắng \"sớm\"", "\"Nắng \"\"sớm\"\"\"")]
    public void Csv_chong_formula_injection_va_escape_dau_nhay(string input, string expected)
    {
        Assert.Equal(expected, StatisticsController.Csv(input));
    }

    [Theory]
    [InlineData(0, "--:--")]
    [InlineData(65, "1:05")]
    [InlineData(3725, "1:02:05")]
    public void Dinh_dang_thoi_luong(int seconds, string expected)
    {
        Assert.Equal(expected, seconds.ToDuration());
    }

    [Fact]
    public void Ten_viet_tat_cho_anh_dai_dien()
    {
        Assert.Equal("MA", "Minh Anh".Initials());
        Assert.Equal("MT", "Đặng Minh Thư".Initials());
        Assert.Equal("L", "lan".Initials());
        Assert.Equal("?", ((string?)null).Initials());
    }

    [Fact]
    public async Task CacheService_luu_ket_qua_va_InvalidateAll_xoa_toan_bo()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new CacheService(memory);
        var calls = 0;
        Task<int> Factory() => Task.FromResult(++calls);

        Assert.Equal(1, await cache.GetOrCreateAsync("k", Factory, TimeSpan.FromMinutes(1)));
        Assert.Equal(1, await cache.GetOrCreateAsync("k", Factory, TimeSpan.FromMinutes(1)));   // lấy từ cache

        cache.InvalidateAll();
        Assert.Equal(2, await cache.GetOrCreateAsync("k", Factory, TimeSpan.FromMinutes(1)));   // tính lại
    }
}

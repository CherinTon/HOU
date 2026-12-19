using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace MelodyShare.Services;

/// <summary>Tên khoá cache dùng chung để tránh gõ sai.</summary>
public static class CacheKeys
{
    public const string ActiveGenres = "genres:active";
    public const string HomeTrending = "home:trending";
    public const string HomeNewest = "home:newest";
    public const string HomePlaylists = "home:playlists";
    public const string HomeCounters = "home:counters";
    public const string Statistics = "stats:dashboard";
    public const string PendingCount = "moderation:pending-count";
}

public interface ICacheService
{
    /// <summary>Lấy từ cache, nếu chưa có thì gọi factory rồi lưu lại.</summary>
    Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan absolute, TimeSpan? sliding = null);

    void Remove(string key);

    /// <summary>Làm mất hiệu lực toàn bộ dữ liệu cache của ứng dụng (sau khi dữ liệu thay đổi).</summary>
    void InvalidateAll();
}

/// <summary>
/// Bọc IMemoryCache: mọi mục cache gắn với một CancellationChangeToken dùng chung,
/// nên chỉ cần huỷ token là xoá được toàn bộ cache khi dữ liệu thay đổi.
/// </summary>
public class CacheService : ICacheService
{
    private static CancellationTokenSource _resetToken = new();
    private static readonly object Sync = new();

    private readonly IMemoryCache _cache;

    public CacheService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan absolute, TimeSpan? sliding = null)
    {
        if (_cache.TryGetValue(key, out T? cached) && cached is not null)
        {
            return cached;
        }

        var value = await factory();
        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = absolute,
            SlidingExpiration = sliding
        };
        options.AddExpirationToken(new CancellationChangeToken(_resetToken.Token));
        _cache.Set(key, value, options);
        return value;
    }

    public void Remove(string key) => _cache.Remove(key);

    public void InvalidateAll()
    {
        lock (Sync)
        {
            var old = _resetToken;
            _resetToken = new CancellationTokenSource();
            old.Cancel();
            old.Dispose();
        }
    }
}

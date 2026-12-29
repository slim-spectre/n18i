using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

public static class DistributedCacheExtensions
{
    private static readonly DistributedCacheEntryOptions DefaultOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30),
        SlidingExpiration = TimeSpan.FromMinutes(10)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false 
    };

    public static async Task<T?> GetOrCreateAsync<T>(
        this IDistributedCache cache,
        string key,
        Func<CancellationToken, Task<T?>> factory,
        DistributedCacheEntryOptions? options = null,
        ILogger? logger = null,
        CancellationToken ct = default)
    {
        var cachedBytes = await cache.GetAsync(key, ct);
        if (cachedBytes is not null)
        {
            logger?.LogInformation("Cache HIT: {Key}", key);
            return JsonSerializer.Deserialize<T>(cachedBytes, JsonOptions);
        }

        logger?.LogInformation("Cache MISS: {Key}", key);
        var result = await factory(ct);

        if (result is null) return default;
        
        var serialized = JsonSerializer.SerializeToUtf8Bytes(result, JsonOptions);
        await cache.SetAsync(key, serialized, options ?? DefaultOptions, ct);

        return result;
    }
}
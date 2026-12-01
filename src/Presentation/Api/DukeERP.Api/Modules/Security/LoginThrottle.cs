using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace DukeERP.Api.Modules.Security;

// A single API instance is supported. Distributed deployments need a shared limiter.
public sealed class LoginThrottle : IDisposable
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = 10000 });
    private readonly object _sync = new();

    public bool TryAttempt(string username, string address)
    {
        var userKey = "user:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(username.Trim().ToUpperInvariant())));
        lock (_sync) { return Take("ip:" + address, 30) && Take(userKey, 5); }
    }

    private bool Take(string key, int limit)
    {
        if (!_cache.TryGetValue<Window>(key, out var window))
        {
            window = new Window();
            _cache.Set(key, window, new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(15)).SetSize(1));
            // Capacity exhaustion must not allow untracked login attempts.
            if (!_cache.TryGetValue<Window>(key, out var stored) || !ReferenceEquals(stored, window)) return false;
        }
        if (window!.Count >= limit) return false;
        window.Count++;
        return true;
    }

    public void Dispose() => _cache.Dispose();
    private sealed class Window { public int Count { get; set; } }
}

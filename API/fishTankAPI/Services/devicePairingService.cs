using Microsoft.Extensions.Caching.Memory;
namespace FISHTANKAPI.Services;

public class DevicePairingService
{
    private readonly IMemoryCache _cache;
    public DevicePairingService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public string GeneratePairingCode(int userId, string deviceName)
    {
        string code = Guid.NewGuid().ToString("N")[..8].ToUpper();

        _cache.Set($"pair:{code}", new PairingPayload(userId, deviceName), TimeSpan.FromMinutes(10));

        return code;
    }
    
    public PairingPayload? RedeemCode(string code)
    {
        string key = $"pair:{code}";
        if (_cache.TryGetValue(key, out PairingPayload? payload))
        {
            _cache.Remove(key); // One-time use
            return payload;
        }
        return null;
    }
    public record PairingPayload(int UserId, string DeviceName);
}
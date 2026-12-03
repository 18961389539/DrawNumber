using System.Security.Cryptography;
using System.Text;

namespace DigitalPainting.Api.Services;

// 视频与下载使用短时签名票据，避免把 JWT 暴露在浏览器原生 <video>/下载地址中。
public class MediaTicketService
{
    public const string TaskMediaPurpose = "task-media";
    public const string FileDownloadPurpose = "file-download";

    private readonly byte[] _key;

    public MediaTicketService(IConfiguration config)
    {
        var secret = config["Jwt:Secret"]
            ?? throw new InvalidOperationException("缺少 Jwt:Secret 配置，无法签发媒体访问票据。");
        _key = SHA256.HashData(Encoding.UTF8.GetBytes($"media-ticket:{secret}"));
    }

    public string Create(string purpose, int resourceId, int userId, TimeSpan ttl)
    {
        var expiresAt = DateTimeOffset.UtcNow.Add(ttl).ToUnixTimeSeconds();
        var payload = $"{purpose}|{resourceId}|{userId}|{expiresAt}";
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        var signature = HMACSHA256.HashData(_key, payloadBytes);
        return $"{ToBase64Url(payloadBytes)}.{ToBase64Url(signature)}";
    }

    public bool TryValidate(string token, string purpose, int resourceId, out int userId)
    {
        userId = 0;
        var parts = token.Split('.');
        if (parts.Length != 2) return false;

        try
        {
            var payloadBytes = FromBase64Url(parts[0]);
            var expected = HMACSHA256.HashData(_key, payloadBytes);
            var actual = FromBase64Url(parts[1]);
            if (!CryptographicOperations.FixedTimeEquals(expected, actual)) return false;

            var fields = Encoding.UTF8.GetString(payloadBytes).Split('|');
            if (fields.Length != 4) return false;
            if (fields[0] != purpose) return false;
            if (!int.TryParse(fields[1], out var targetId) || targetId != resourceId) return false;
            if (!int.TryParse(fields[2], out var uid)) return false;
            if (!long.TryParse(fields[3], out var expiresAt)) return false;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expiresAt) return false;

            userId = uid;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = (base64.Length % 4) switch
        {
            2 => base64 + "==",
            3 => base64 + "=",
            _ => base64
        };
        return Convert.FromBase64String(base64);
    }
}

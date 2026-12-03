using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DigitalPainting.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace DigitalPainting.Api.Services;

public class JwtService
{
    private readonly string _secret;
    public JwtService(IConfiguration config)
    {
        _secret = config["Jwt:Secret"]
            ?? throw new InvalidOperationException("缺少 Jwt:Secret 配置，无法签发访问令牌。");
        if (Encoding.UTF8.GetByteCount(_secret) < 32)
            throw new InvalidOperationException("Jwt:Secret 长度不足 32 字节，请配置更长的签发密钥。");
    }

    public SymmetricSecurityKey GetKey() => new(Encoding.UTF8.GetBytes(_secret));

    public string GenerateToken(SysUser user)
    {
        var creds = new SigningCredentials(GetKey(), SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("displayName", user.DisplayName)
        };
        var token = new JwtSecurityToken(
            issuer: "DigitalPaintingPlatform",
            audience: "DigitalPaintingUsers",
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: creds
        );
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

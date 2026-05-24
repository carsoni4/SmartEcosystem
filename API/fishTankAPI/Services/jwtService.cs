using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace FISHTANKAPI.Services;
public class JwtTokenService
{
    private readonly IConfiguration _config;
    private readonly JwtSecurityTokenHandler _tokenHandler = new JwtSecurityTokenHandler();
    private readonly TokenValidationParameters _validationParameters;

    public JwtTokenService(IConfiguration config)
    {
        _config = config;

        var jwtSettings = _config.GetSection("Jwt");
        string jwtKey = jwtSettings["Key"] ?? throw new InvalidOperationException("JWT key is missing from appsettings.config");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        //This is declared again to be used with the websocket. Should be the same in program.cs for the rest of the http endpoints
        _validationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidateIssuer = true,
            ValidIssuer = jwtSettings["Issuer"],
            ValidateAudience = true,
            ValidAudience = jwtSettings["Audience"],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    }

    public string GenerateToken(int userId, string username)
    {
        var jwtSettings = _config.GetSection("Jwt");
        String jwtKey = jwtSettings["Key"] ?? throw new InvalidOperationException("JWT key is missing from appsettings.config");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));

        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim("userId", userId.ToString()),
            new Claim("username", username),
            new Claim("tokenType", "user"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        String expiresMinutes = jwtSettings["ExpiresMinutes"] ?? throw new InvalidOperationException("JWT ExpiresMinutes is missing from appsettings.config");

        var token = new JwtSecurityToken(
            issuer: jwtSettings["Issuer"],
            audience: jwtSettings["Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(
                int.Parse(expiresMinutes)
            ),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateDeviceToken(int deviceId, int userId, string jti)
    {
        var jwtSettings = _config.GetSection("Jwt");
        String jwtKey = jwtSettings["Key"] ?? throw new InvalidOperationException("JWT key is missing from appsettings.config");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim("deviceId", deviceId.ToString()),
            new Claim("userId", userId.ToString()),
            new Claim("tokenType", "device"),
            new Claim(JwtRegisteredClaimNames.Jti, jti),
        };

        var token = new JwtSecurityToken(
            issuer: jwtSettings["Issuer"],
            audience: jwtSettings["Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddYears(100), //Device Tokens Should Not Expire
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    //Validates JWT and returns true if valid
    public bool TryValidateToken(string token, out ClaimsPrincipal? principal)
    {
        principal = null;
        try
        {
           principal =  _tokenHandler.ValidateToken(token, _validationParameters, out _);
           return true;
        }
        catch
        {
            return false;
        }

    }
}

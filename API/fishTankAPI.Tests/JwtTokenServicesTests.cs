using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using FISHTANKAPI.Services;

namespace FISHTANKAPI.Tests
{
    public class JwtTokenServiceTests
    {
        private IConfiguration BuildConfig(
            string? key = "super_secret_test_key_12345_very_long",
            string issuer = "TestIssuer",
            string audience = "TestAudience",
            string? expiresMinutes = "60")
        {
            var data = new Dictionary<string, string?>()
            {
                ["Jwt:Issuer"] = issuer,
                ["Jwt:Audience"] = audience,
                ["Jwt:Key"] = key,
                ["Jwt:ExpiresMinutes"] = expiresMinutes
            };

            return new ConfigurationBuilder()
                .AddInMemoryCollection(data)
                .Build();
        }

        [Fact]
        public void Constructor_MissingJwtKey_Throws()
        {
            var config = BuildConfig(key: null);

            Action act = () => new JwtTokenService(config);

            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*JWT key is missing*");
        }

        [Fact]
        public void GenerateToken_ReturnsValidJwt_WithExpectedClaims()
        {
            var service = new JwtTokenService(BuildConfig());

            var token = service.GenerateToken(123, "ryan");

            token.Should().NotBeNullOrWhiteSpace();

            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

            jwt.Claims.First(c => c.Type == "userId").Value.Should().Be("123");
            jwt.Claims.First(c => c.Type == "username").Value.Should().Be("ryan");
            jwt.Claims.First(c => c.Type == "tokenType").Value.Should().Be("user");
            jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Jti).Value.Should().NotBeNullOrWhiteSpace();
        }

        [Fact]
        public void GenerateToken_MissingExpiresMinutes_Throws()
        {
            var service = new JwtTokenService(BuildConfig(expiresMinutes: null));

            Action act = () => service.GenerateToken(1, "user");

            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*JWT ExpiresMinutes is missing*");
        }

        [Fact]
        public void GenerateDeviceToken_ReturnsValidJwt_WithExpectedClaims()
        {
            var service = new JwtTokenService(BuildConfig());

            var token = service.GenerateDeviceToken(55, 77, "device-jti");

            token.Should().NotBeNullOrWhiteSpace();

            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

            jwt.Claims.First(c => c.Type == "deviceId").Value.Should().Be("55");
            jwt.Claims.First(c => c.Type == "userId").Value.Should().Be("77");
            jwt.Claims.First(c => c.Type == "tokenType").Value.Should().Be("device");
            jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Jti).Value.Should().Be("device-jti");
        }

        [Fact]
        public void TryValidateToken_ValidUserToken_ReturnsTrue_AndPrincipal()
        {
            var service = new JwtTokenService(BuildConfig());
            var token = service.GenerateToken(5, "ryan");

            var valid = service.TryValidateToken(token, out ClaimsPrincipal? principal);

            valid.Should().BeTrue();
            principal.Should().NotBeNull();
            principal!.FindFirst("userId")!.Value.Should().Be("5");
            principal.FindFirst("username")!.Value.Should().Be("ryan");
            principal.FindFirst("tokenType")!.Value.Should().Be("user");
        }

        [Fact]
        public void TryValidateToken_InvalidToken_ReturnsFalse()
        {
            var service = new JwtTokenService(BuildConfig());

            var valid = service.TryValidateToken("this-is-not-a-real-token", out ClaimsPrincipal? principal);

            valid.Should().BeFalse();
            principal.Should().BeNull();
        }
    }
}
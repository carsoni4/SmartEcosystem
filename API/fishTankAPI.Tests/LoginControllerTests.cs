using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using FISHTANKAPI.Controllers;
using FISHTANKAPI.Data;
using FISHTANKAPI.DTO;
using FISHTANKAPI.Enums;
using FISHTANKAPI.models;
using FISHTANKAPI.Services;
using System.Security.Claims;
using Xunit;

namespace FISHTANKAPI.Tests.Controllers
{
    public class LoginControllerTests
    {
        private AppDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            var db = new AppDbContext(options);
            db.Database.EnsureCreated();
            return db;
        }

        private loginController GetController(AppDbContext db, string tokenType = "user", string userId = "1")
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"Jwt:ExpiresMinutes", "60"}
            }).Build();

            var controller = new loginController(
                new JwtTokenService(config),
                db,
                new PasswordHasher<Login>());

            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("userId", userId),
                new Claim("tokenType", tokenType)
            }, "TestAuth"));

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            };

            return controller;
        }

        private Login CreateLogin(int userId = 1, string username = "user1", string email = "user1@test.com", string password = "Password123!", LoginType type = LoginType.User)
        {
            var hasher = new PasswordHasher<Login>();
            var user = new Login
            {
                userId = userId,
                username = username,
                email = email,
                loginType = type,
                passwordHash = ""
            };

            user.passwordHash = hasher.HashPassword(user, password);
            return user;
        }

        [Fact]
        public async Task userInfo_Unauthorized_WhenNoUserToken()
        {
            var result = await GetController(GetInMemoryDbContext(), "device").userInfo(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task userInfo_Unauthorized_WhenWrongUser()
        {
            var result = await GetController(GetInMemoryDbContext(), "user", "2").userInfo(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task userInfo_NotFound_ReturnsNotFound()
        {
            var result = await GetController(GetInMemoryDbContext()).userInfo(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task userInfo_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var result = await GetController(db).userInfo(1);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task Login_NullDto_ReturnsUnauthorized()
        {
            var result = await GetController(GetInMemoryDbContext()).Login(null!);

            result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task Login_UnknownUser_ReturnsUnauthorized()
        {
            var dto = new LoginDTO { username = "missing", password = "Password123!" };

            var result = await GetController(GetInMemoryDbContext()).Login(dto);

            result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task Login_BadPassword_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var dto = new LoginDTO { username = "user1", password = "wrong" };

            var result = await GetController(db).Login(dto);

            result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task Login_ValidCredentials_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var dto = new LoginDTO { username = "user1", password = "Password123!" };

            var result = await GetController(db).Login(dto);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task createLogin_NoEmail_ReturnsBadRequest()
        {
            var dto = new LoginDTO { username = "user1", password = "Password123!" };

            var result = await GetController(GetInMemoryDbContext()).createLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task createLogin_DuplicateUsername_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var dto = new LoginDTO { username = "user1", email = "new@test.com", password = "Password123!" };

            var result = await GetController(db).createLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task createLogin_DuplicateEmail_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var dto = new LoginDTO { username = "newuser", email = "user1@test.com", password = "Password123!" };

            var result = await GetController(db).createLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task createLogin_InvalidEmail_ReturnsBadRequest()
        {
            var dto = new LoginDTO { username = "user1", email = "bad", password = "Password123!" };

            var result = await GetController(GetInMemoryDbContext()).createLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task createLogin_Valid_ReturnsOk()
        {
            var dto = new LoginDTO { username = "user1", email = "user1@test.com", password = "Password123!" };

            var result = await GetController(GetInMemoryDbContext()).createLogin(dto);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task changePassword_InvalidDto_ReturnsBadRequest()
        {
            var result = await GetController(GetInMemoryDbContext()).changePassword(null!);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task changePassword_Unauthorized_ReturnsUnauthorized()
        {
            var result = await GetController(GetInMemoryDbContext(), "device").changePassword(new passwordChangeDTO
            {
                oldPassword = "old",
                newPassword = "new"
            });

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task changePassword_UserMissing_ReturnsNotFound()
        {
            var result = await GetController(GetInMemoryDbContext()).changePassword(new passwordChangeDTO
            {
                oldPassword = "old",
                newPassword = "new"
            });

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task changePassword_BadOldPassword_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var result = await GetController(db).changePassword(new passwordChangeDTO
            {
                oldPassword = "wrong",
                newPassword = "new"
            });

            result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task changePassword_Valid_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var result = await GetController(db).changePassword(new passwordChangeDTO
            {
                oldPassword = "Password123!",
                newPassword = "NewPassword123!"
            });

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task updateLogin_Unauthorized_ReturnsUnauthorized()
        {
            var dto = new LoginDTO { username = "user1", email = "user1@test.com", password = "Password1234"};

            var result = await GetController(GetInMemoryDbContext(), "device").updateLogin(dto);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task updateLogin_EmptyFields_ReturnsBadRequest()
        {
            var dto = new LoginDTO { username = "", email = "", password = "Password1234" };

            var result = await GetController(GetInMemoryDbContext()).updateLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task updateLogin_InvalidEmail_ReturnsBadRequest()
        {
            var dto = new LoginDTO { username = "user1", email = "bad", password = "Password1234" };

            var result = await GetController(GetInMemoryDbContext()).updateLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task updateLogin_DuplicateUsername_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin(1, "user1", "user1@test.com"));
            db.logins.Add(CreateLogin(2, "user2", "user2@test.com"));
            await db.SaveChangesAsync();

            var dto = new LoginDTO { username = "user2", email = "new@test.com", password = "Password1234" };

            var result = await GetController(db).updateLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task updateLogin_DuplicateEmail_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin(1, "user1", "user1@test.com"));
            db.logins.Add(CreateLogin(2, "user2", "user2@test.com"));
            await db.SaveChangesAsync();

            var dto = new LoginDTO { username = "newuser", email = "user2@test.com", password = "Password1234" };

            var result = await GetController(db).updateLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task updateLogin_UserMissing_ReturnsNotFound()
        {
            var dto = new LoginDTO { username = "user1", email = "user1@test.com", password = "Password1234" };

            var result = await GetController(GetInMemoryDbContext()).updateLogin(dto);

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task updateLogin_Valid_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var dto = new LoginDTO { username = "updated", email = "updated@test.com", password = "Password1234" };

            var result = await GetController(db).updateLogin(dto);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task userInfo_MissingUserIdClaim_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"Jwt:ExpiresMinutes", "60"}
            }).Build();

            var controller = new loginController(
                new JwtTokenService(config),
                db,
                new PasswordHasher<Login>());

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity())
                }
            };

            var result = await controller.userInfo(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task userInfo_NullUserPicture_ReturnsNoPicture()
        {
            var db = GetInMemoryDbContext();
            var login = CreateLogin();
            login.userPicture = null;
            db.logins.Add(login);
            await db.SaveChangesAsync();

            var result = await GetController(db).userInfo(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().NotBeNull();
            ok.Value!.GetType().GetProperty("userPicture")!.GetValue(ok.Value)!.Should().Be("NOPICTURE");
        }

        [Fact]
        public async Task Login_EmptyUsername_ReturnsUnauthorized()
        {
            var dto = new LoginDTO { username = "", password = "Password123!" };

            var result = await GetController(GetInMemoryDbContext()).Login(dto);

            result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task Login_EmptyPassword_ReturnsUnauthorized()
        {
            var dto = new LoginDTO { username = "user1", password = "" };

            var result = await GetController(GetInMemoryDbContext()).Login(dto);

            result.Should().BeOfType<UnauthorizedObjectResult>();
        }

        [Fact]
        public async Task createLogin_InvalidUserPicture_ReturnsBadRequest()
        {
            var dto = new LoginDTO
            {
                username = "user1",
                email = "user1@test.com",
                password = "Password123!",
                userPicture = "not-base64"
            };

            var result = await GetController(GetInMemoryDbContext()).createLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task createLogin_ValidWithUserPicture_ReturnsOk()
        {
            var dto = new LoginDTO
            {
                username = "user1",
                email = "user1@test.com",
                password = "Password123!",
                // valid 1x1 PNG
                userPicture = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO7Z0L8AAAAASUVORK5CYII="
            };

            var result = await GetController(GetInMemoryDbContext()).createLogin(dto);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task createLogin_TrimmedUsernameAndLowerEmail_SavesNormalizedValues()
        {
            var db = GetInMemoryDbContext();

            var dto = new LoginDTO
            {
                username = "  user1  ",
                email = "  USER1@Test.Com  ",
                password = "Password123!"
            };

            var result = await GetController(db).createLogin(dto);

            result.Should().BeOfType<OkObjectResult>();

            db.logins.Should().ContainSingle();
            db.logins.First().username.Should().Be("user1");
            db.logins.First().email.Should().Be("user1@test.com");
        }

        [Fact]
        public async Task changePassword_EmptyNewPassword_ReturnsBadRequest()
        {
            var result = await GetController(GetInMemoryDbContext()).changePassword(new passwordChangeDTO
            {
                oldPassword = "old",
                newPassword = ""
            });

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task changePassword_EmptyOldPassword_ReturnsBadRequest()
        {
            var result = await GetController(GetInMemoryDbContext()).changePassword(new passwordChangeDTO
            {
                oldPassword = "",
                newPassword = "new"
            });

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task updateLogin_MissingUserIdClaim_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"Jwt:ExpiresMinutes", "60"}
            }).Build();

            var controller = new loginController(
                new JwtTokenService(config),
                db,
                new PasswordHasher<Login>());

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity())
                }
            };

            var dto = new LoginDTO { username = "user1", email = "user1@test.com", password = "Password123!" };

            var result = await controller.updateLogin(dto);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task updateLogin_InvalidUserPicture_ReturnsBadRequest()
        {
            var dto = new LoginDTO
            {
                username = "user1",
                email = "user1@test.com",
                password = "Password123!",
                userPicture = "not-base64"
            };

            var result = await GetController(GetInMemoryDbContext()).updateLogin(dto);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task updateLogin_TrimmedUsernameAndLowerEmail_UpdatesNormalizedValues()
        {
            var db = GetInMemoryDbContext();
            db.logins.Add(CreateLogin());
            await db.SaveChangesAsync();

            var dto = new LoginDTO
            {
                username = "  updated  ",
                email = "  UPDATED@Test.Com  ",
                password = "Password1234"
            };

            var result = await GetController(db).updateLogin(dto);

            result.Should().BeOfType<OkObjectResult>();
            db.logins.First().username.Should().Be("updated");
            db.logins.First().email.Should().Be("updated@test.com");
        }
    }
}
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Controllers;
using FISHTANKAPI.Data;
using FISHTANKAPI.models;
using FISHTANKAPI.Services;
using FISHTANKAPI.Enums;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Xunit;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace FISHTANKAPI.Tests.Controllers
{
    public class DeviceControllerTests
    {

        private Device CreateDevice(int deviceId = 1, int userId = 1, string name = "test")
        {
            return new Device
            {
                deviceId = deviceId,
                userId = userId,
                deviceName = name,
                isActive = true,
                tokenId = $"t{deviceId}",
                createdAt = DateTime.UtcNow
            };
        }

        private Login CreateLogin(int userId, string email, string username, LoginType type)
        {
            return new Login
            {
                userId = userId,
                username = username,
                email = email,
                passwordHash = "hash",
                loginType = type
            };
        }

        private DeviceUser CreateDeviceUser(int deviceId, int userId, DeviceUserType type)
        {
            return new DeviceUser
            {
                deviceId = deviceId,
                userId = userId,
                type = type
            };
        }

        private AppDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var dbContext = new AppDbContext(options);
            dbContext.Database.EnsureCreated();
            return dbContext;
        }

        private DeviceController GetController(AppDbContext db, string tokenType = "user", string userId = "1")
        {
            var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var pairing = new DevicePairingService(memoryCache);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"EmailSettings:From", "test@fishtank.com"},
                {"EmailSettings:SmtpServer", "localhost"},
                {"EmailSettings:Username", "test"},
                {"EmailSettings:Password", "test"},
                {"EmailSettings:Port", "25"}
            }).Build();

            var jwt = new JwtTokenService(config);
            var email = new emailService(config);
            var controller = new DeviceController(pairing, db, jwt, email);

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

        [Fact]
        public async Task registerDevice_InvalidCode_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.registerDevice("bad");

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task deactivateDevice_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.deactivateDevice(1);

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task deactivateDevice_Success_DeactivatesAndReturnsOk()
        {
            var db = GetInMemoryDbContext();


            db.devices.Add(CreateDevice(1, 1, "d1"));
            
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.deactivateDevice(1);

            result.Should().BeOfType<OkObjectResult>();
            db.devices.First().isActive.Should().BeFalse();
        }

        [Fact]
        public async Task updateDeviceName_EmptyName_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.updateDeviceName(1, "");

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task updateDeviceName_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.updateDeviceName(1, "new");

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task updateDeviceName_Success_ReturnsOk()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "d1"));
           
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.updateDeviceName(1, "new");

            result.Should().BeOfType<OkObjectResult>();
            db.devices.First().deviceName.Should().Be("new");
        }

        [Fact]
        public async Task getDevices_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.getDevices();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getDevices_Success_ReturnsDevices()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "d1"));
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.getDevices();

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task sharedDevices_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.sharedDevices(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task declineShare_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.declineShare(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public void generatePairingCode_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = controller.generatePairingCode("tank1");

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public void generatePairingCode_Success_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "user");

            var result = controller.generatePairingCode("tank1");

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task shareDevice_ConflictAlreadyShared_ReturnsConflict()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "d1"));
            db.logins.Add(CreateLogin(1, "owner@test.com", "owner", LoginType.Admin));
            db.logins.Add(CreateLogin(2, "user@test.com", "user", LoginType.User));
            db.deviceUsers.Add(CreateDeviceUser(1, 2, DeviceUserType.Pending));

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.shareDevice(1, "user@test.com");

            result.Should().BeOfType<ConflictObjectResult>();
        }

        [Fact]
        public async Task registerDevice_ValidCode_ReturnsOkAndCreatesDevice()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var pairResult = controller.generatePairingCode("tank1") as OkObjectResult;
            var code = (string)pairResult!.Value!.GetType().GetProperty("code")!.GetValue(pairResult.Value)!;

            var result = await controller.registerDevice(code);

            result.Should().BeOfType<OkObjectResult>();
            db.devices.Should().ContainSingle();
            db.devices.First().deviceName.Should().Be("tank1");
        }

        [Fact]
        public async Task deactivateDevice_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.deactivateDevice(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task deactivateDevice_RemovesSharedUsers()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "d1"));
            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Owner));

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.deactivateDevice(1);

            result.Should().BeOfType<OkObjectResult>();
            db.deviceUsers.Should().BeEmpty();
        }

        [Fact]
        public async Task updateDeviceName_Unauthorized_WhenTokenTypeInvalid()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.updateDeviceName(1, "new");

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getDevices_MissingUserId_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();

            var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var pairing = new DevicePairingService(memoryCache);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"EmailSettings:From", "test@fishtank.com"},
                {"EmailSettings:SmtpServer", "localhost"},
                {"EmailSettings:Username", "test"},
                {"EmailSettings:Password", "test"},
                {"EmailSettings:Port", "25"}
            }).Build();

            var controller = new DeviceController(pairing, db, new JwtTokenService(config), new emailService(config));
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim("tokenType", "user")
                    }, "TestAuth"))
                }
            };

            var result = await controller.getDevices();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task sharedDevices_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.sharedDevices(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task sharedDevices_Success_UpdatesToShared()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Pending));

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.sharedDevices(1);

            result.Should().BeOfType<OkResult>();
            db.deviceUsers.First().type.Should().Be(DeviceUserType.Shared);
        }

        [Fact]
        public async Task declineShare_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.declineShare(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task declineShare_Success_RemovesInvite()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Pending));

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.declineShare(1);

            result.Should().BeOfType<OkResult>();
            db.deviceUsers.Should().BeEmpty();
        }

        [Fact]
        public async Task shareDevice_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.shareDevice(1, "user@test.com");

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task shareDevice_DeviceNotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.shareDevice(1, "user@test.com");

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task shareDevice_OwnerLoginMissing_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "d1"));

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.shareDevice(1, "user@test.com");

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task shareDevice_TargetUserMissing_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "d1"));
            db.logins.Add(CreateLogin(1, "owner@test.com", "owner", LoginType.Admin));

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.shareDevice(1, "missing@test.com");

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task shareDevice_SelfShare_ReturnsConflict()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "d1"));
            db.logins.Add(CreateLogin(1, "owner@test.com", "owner", LoginType.Admin));

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.shareDevice(1, "owner@test.com");

            result.Should().BeOfType<ConflictObjectResult>();
        }

        [Fact]
        public void generatePairingCode_MissingUserId_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();

            var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var pairing = new DevicePairingService(memoryCache);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"EmailSettings:From", "test@fishtank.com"},
                {"EmailSettings:SmtpServer", "localhost"},
                {"EmailSettings:Username", "test"},
                {"EmailSettings:Password", "test"},
                {"EmailSettings:Port", "25"}
            }).Build();

            var controller = new DeviceController(pairing, db, new JwtTokenService(config), new emailService(config));
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim("tokenType", "user")
                    }, "TestAuth"))
                }
            };

            var result = controller.generatePairingCode("tank1");

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task declineShare_OwnerInvite_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Owner));
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.declineShare(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task updateDeviceName_TrimmedName_SavesTrimmedValue()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "old"));
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.updateDeviceName(1, "   new name   ");

            result.Should().BeOfType<OkObjectResult>();
            db.devices.First().deviceName.Should().Be("new name");
        }

        [Fact]
        public async Task getDevices_NoDevices_ReturnsEmptyList()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.getDevices();

            result.Should().BeOfType<OkObjectResult>();

            var ok = result as OkObjectResult;
            ok!.Value.Should().NotBeNull();
        }

        [Fact]
        public async Task getDevices_ReturnsOnlyDevicesForCurrentUser()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "mine"));
            db.devices.Add(CreateDevice(2, 2, "not mine"));
            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.getDevices();

            result.Should().BeOfType<OkObjectResult>();

            var ok = result as OkObjectResult;
            var devices = ok!.Value as IEnumerable<object>;

            devices.Should().HaveCount(1);
        }

        [Fact]
        public async Task deactivateDevice_RemovesOnlyMatchingSharedUsers()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "d1"));
            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Owner));
            db.deviceUsers.Add(CreateDeviceUser(2, 2, DeviceUserType.Shared));

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.deactivateDevice(1);

            result.Should().BeOfType<OkObjectResult>();
            db.deviceUsers.Should().ContainSingle(x => x.deviceId == 2);
        }

        [Fact]
        public async Task sharedDevices_AlreadyShared_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Shared));
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.sharedDevices(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task declineShare_SharedInvite_RemovesRecord()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Shared));
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.declineShare(1);

            result.Should().BeOfType<OkResult>();
            db.deviceUsers.Should().BeEmpty();
        }

        [Fact]
        public async Task getPendingInvites_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.getPendingInvites();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getPendingInvites_NoPendingInvites_ReturnsEmptyList()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.getPendingInvites();

            result.Should().BeOfType<OkObjectResult>();

            var ok = result as OkObjectResult;
            var invites = ok!.Value as IEnumerable<object>;

            invites.Should().NotBeNull();
            invites.Should().BeEmpty();
        }

        [Fact]
        public async Task getPendingInvites_Success_ReturnsPendingInvites()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 2, "shared tank"));
            db.logins.Add(CreateLogin(2, "owner@test.com", "ownerUser", LoginType.Admin));
            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Pending));

            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.getPendingInvites();

            result.Should().BeOfType<OkObjectResult>();

            var ok = result as OkObjectResult;
            var invites = ok!.Value as IEnumerable<object>;

            invites.Should().NotBeNull();
            invites.Should().HaveCount(1);
        }

        [Fact]
        public async Task getDeviceUsers_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.getDeviceUsers(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getDeviceUsers_NotOwner_ReturnsForbid()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 2, DeviceUserType.Owner));
            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.getDeviceUsers(1);

            result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task getDeviceUsers_Owner_ReturnsAllUsers()
        {
            var db = GetInMemoryDbContext();

            db.logins.Add(CreateLogin(1, "owner@test.com", "owner", LoginType.Admin));
            db.logins.Add(CreateLogin(2, "shared@test.com", "shared", LoginType.User));

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Owner));
            db.deviceUsers.Add(CreateDeviceUser(1, 2, DeviceUserType.Shared));

            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.getDeviceUsers(1);

            result.Should().BeOfType<OkObjectResult>();

            var ok = result as OkObjectResult;
            var users = ok!.Value as IEnumerable<object>;

            users.Should().NotBeNull();
            users.Should().HaveCount(2);
        }

        [Fact]
        public async Task revokeDeviceAccess_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.revokeDeviceAccess(1, 2);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task revokeDeviceAccess_NotOwner_ReturnsForbid()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 2, DeviceUserType.Owner));
            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.revokeDeviceAccess(1, 2);

            result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task revokeDeviceAccess_SelfRevoke_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Owner));
            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.revokeDeviceAccess(1, 1);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task revokeDeviceAccess_TargetUserNotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Owner));
            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.revokeDeviceAccess(1, 2);

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task revokeDeviceAccess_Success_RemovesUserAndReturnsOk()
        {
            var db = GetInMemoryDbContext();

            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Owner));
            db.deviceUsers.Add(CreateDeviceUser(1, 2, DeviceUserType.Shared));

            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.revokeDeviceAccess(1, 2);

            result.Should().BeOfType<OkObjectResult>();
            db.deviceUsers.Should().ContainSingle(x => x.userId == 1);
        }

        [Fact]
        public async Task getSharedDevices_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, "device");

            var result = await controller.getSharedDevices();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getSharedDevices_NoSharedDevices_ReturnsEmptyList()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.getSharedDevices();

            result.Should().BeOfType<OkObjectResult>();

            var ok = result as OkObjectResult;
            var devices = ok!.Value as IEnumerable<object>;

            devices.Should().NotBeNull();
            devices.Should().BeEmpty();
        }

        [Fact]
        public async Task getSharedDevices_Success_ReturnsSharedDevices()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 2, "shared tank"));
            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Shared));

            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            var result = await controller.getSharedDevices();

            result.Should().BeOfType<OkObjectResult>();

            var ok = result as OkObjectResult;
            var devices = ok!.Value as IEnumerable<object>;

            devices.Should().NotBeNull();
            devices.Should().HaveCount(1);
        }

        [Fact]
        public async Task updateDeviceName_MissingUserIdClaim_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();

            var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var pairing = new DevicePairingService(memoryCache);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"EmailSettings:From", "test@fishtank.com"},
                {"EmailSettings:SmtpServer", "localhost"},
                {"EmailSettings:Username", "test"},
                {"EmailSettings:Password", "test"},
                {"EmailSettings:Port", "25"}
            }).Build();

            var controller = new DeviceController(pairing, db, new JwtTokenService(config), new emailService(config));
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim("tokenType", "user")
                    }, "TestAuth"))
                }
            };

            var result = await controller.updateDeviceName(1, "new");

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task updateDeviceName_MissingTokenTypeClaim_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();

            var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var pairing = new DevicePairingService(memoryCache);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"EmailSettings:From", "test@fishtank.com"},
                {"EmailSettings:SmtpServer", "localhost"},
                {"EmailSettings:Username", "test"},
                {"EmailSettings:Password", "test"},
                {"EmailSettings:Port", "25"}
            }).Build();

            var controller = new DeviceController(pairing, db, new JwtTokenService(config), new emailService(config));
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim("userId", "1")
                    }, "TestAuth"))
                }
            };

            var result = await controller.updateDeviceName(1, "new");

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getDevices_MissingTokenTypeClaim_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();

            var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var pairing = new DevicePairingService(memoryCache);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                {"Jwt:Key", "testtesttesttesttesttesttesttest"},
                {"Jwt:Issuer", "test"},
                {"Jwt:Audience", "test"},
                {"EmailSettings:From", "test@fishtank.com"},
                {"EmailSettings:SmtpServer", "localhost"},
                {"EmailSettings:Username", "test"},
                {"EmailSettings:Password", "test"},
                {"EmailSettings:Port", "25"}
            }).Build();

            var controller = new DeviceController(pairing, db, new JwtTokenService(config), new emailService(config));
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim("userId", "1")
                    }, "TestAuth"))
                }
            };

            var result = await controller.getDevices();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task shareDevice_Success_CreatesOwnerAndPendingShare_BeforeEmailFailure()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "tank1"));
            db.logins.Add(CreateLogin(1, "owner@test.com", "owner", LoginType.Admin));
            db.logins.Add(CreateLogin(2, "shared@test.com", "shared", LoginType.User));

            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            await Assert.ThrowsAnyAsync<Exception>(() => controller.shareDevice(1, "shared@test.com"));

            db.deviceUsers.Should().HaveCount(2);
            db.deviceUsers.Should().Contain(x => x.deviceId == 1 && x.userId == 1 && x.type == DeviceUserType.Owner);
            db.deviceUsers.Should().Contain(x => x.deviceId == 1 && x.userId == 2 && x.type == DeviceUserType.Pending);
        }

        [Fact]
        public async Task shareDevice_Success_OwnerAlreadyExists_CreatesPendingShare_BeforeEmailFailure()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(CreateDevice(1, 1, "tank1"));
            db.logins.Add(CreateLogin(1, "owner@test.com", "owner", LoginType.Admin));
            db.logins.Add(CreateLogin(2, "shared@test.com", "shared", LoginType.User));
            db.deviceUsers.Add(CreateDeviceUser(1, 1, DeviceUserType.Owner));

            await db.SaveChangesAsync();

            var controller = GetController(db, "user", "1");

            await Assert.ThrowsAnyAsync<Exception>(() => controller.shareDevice(1, "shared@test.com"));

            db.deviceUsers.Should().HaveCount(2);
            db.deviceUsers.Count(x => x.userId == 1 && x.type == DeviceUserType.Owner).Should().Be(1);
            db.deviceUsers.Should().Contain(x => x.deviceId == 1 && x.userId == 2 && x.type == DeviceUserType.Pending);
        }
    }
}
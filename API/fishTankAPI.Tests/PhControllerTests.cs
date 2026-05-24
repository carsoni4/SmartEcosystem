using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Controllers;
using FISHTANKAPI.Data;
using FISHTANKAPI.models;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace FISHTANKAPI.Tests.Controllers
{
    public class PhControllerTests
    {
        private AppDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            var dbContext = new AppDbContext(options);
            dbContext.Database.EnsureCreated();
            return dbContext;
        }

        private phController GetController(AppDbContext db, string tokenType = "user", string userId = "1")
        {
            var controller = new phController(db);

            var claims = new List<Claim>
            {
                new Claim("tokenType", tokenType)
            };

            if (!string.IsNullOrWhiteSpace(userId))
                claims.Add(new Claim("userId", userId));

            claims.Add(new Claim("username", "TestUser"));
            claims.Add(new Claim(ClaimTypes.Role, "user"));

            var user = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "TestAuth"));

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            };

            return controller;
        }

        private PH CreatePH(
            double value,
            DateTime timestamp,
            int userId = 1,
            int deviceId = 1)
        {
            return new PH
            {
                value = value,
                timestamp = timestamp,
                userId = userId,
                deviceId = deviceId
            };
        }

        private Device CreateDevice(int deviceId = 1, int userId = 1, string name = "tank")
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

        [Fact]
        public async Task getMostRecent()
        {
            var dbContext = GetInMemoryDbContext();
            dbContext.pHs.AddRange(
                CreatePH(7.1, DateTime.UtcNow.AddMinutes(-10)),
                CreatePH(8.3, DateTime.UtcNow)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getMostRecent();

            var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
            var returned = okResult.Value.Should().BeOfType<PH>().Subject;
            returned.value.Should().Be(8.3);
        }

        [Fact]
        public async Task getMostRecent_Unauthorized_ReturnsUnauthorized()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext, "user", "");

            var result = await controller.getMostRecent();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getMostRecent_NoPH_ReturnsNotFound()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext);

            var result = await controller.getMostRecent();

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task getMostRecent_FiltersByUser()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.pHs.AddRange(
                CreatePH(6.0, DateTime.UtcNow.AddMinutes(-1), userId: 2),
                CreatePH(8.5, DateTime.UtcNow.AddMinutes(-5), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.getMostRecent();

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var ph = ok.Value.Should().BeOfType<PH>().Subject;

            ph.userId.Should().Be(1);
            ph.value.Should().Be(8.5);
        }

        [Fact]
        public async Task getAllInOrder()
        {
            var dbContext = GetInMemoryDbContext();
            dbContext.pHs.AddRange(
                CreatePH(7.0, DateTime.UtcNow.AddMinutes(-30)),
                CreatePH(7.5, DateTime.UtcNow.AddMinutes(-20)),
                CreatePH(8.0, DateTime.UtcNow.AddMinutes(-10))
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getAll();

            var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = okResult.Value.Should().BeAssignableTo<List<PH>>().Subject;

            list.Should().HaveCount(3);
            list.First().value.Should().Be(7.0);
            list.Last().value.Should().Be(8.0);
        }

        [Fact]
        public async Task getAll_Unauthorized_ReturnsUnauthorized()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext, "user", "");

            var result = await controller.getAll();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getAll_EmptyDatabase_ReturnsOkEmptyList()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext);

            var result = await controller.getAll();

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<PH>>().Subject;

            list.Should().BeEmpty();
        }

        [Fact]
        public async Task getAll_FiltersByUser()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.pHs.AddRange(
                CreatePH(7.0, DateTime.UtcNow.AddMinutes(-30), userId: 1),
                CreatePH(8.0, DateTime.UtcNow.AddMinutes(-20), userId: 2),
                CreatePH(9.0, DateTime.UtcNow.AddMinutes(-10), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.getAll();

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<PH>>().Subject;

            list.Should().HaveCount(2);
            list.Should().OnlyContain(x => x.userId == 1);
        }

        [Fact]
        public async Task GetLastHours()
        {
            var dbContext = GetInMemoryDbContext();
            dbContext.pHs.AddRange(
                CreatePH(6.5, DateTime.UtcNow.AddHours(-5)),
                CreatePH(7.2, DateTime.UtcNow.AddHours(-1)),
                CreatePH(8.0, DateTime.UtcNow)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getLastHours(2);

            var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
            var returnedList = okResult.Value.Should().BeAssignableTo<List<PH>>().Subject;

            returnedList.Should().HaveCount(2);
            returnedList.Should().OnlyContain(o => o.timestamp >= DateTime.UtcNow.AddHours(-2));
        }

        [Fact]
        public async Task getLastHours_Unauthorized_ReturnsUnauthorized()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext, "user", "");

            var result = await controller.getLastHours(2);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getLastHours_EmptyRange_ReturnsOkEmptyList()
        {
            var dbContext = GetInMemoryDbContext();
            dbContext.pHs.Add(CreatePH(7.0, DateTime.UtcNow.AddHours(-10)));
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getLastHours(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<PH>>().Subject;

            list.Should().BeEmpty();
        }

        [Fact]
        public async Task getLastHours_FiltersByUser()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.pHs.AddRange(
                CreatePH(7.0, DateTime.UtcNow.AddMinutes(-30), userId: 1),
                CreatePH(8.0, DateTime.UtcNow.AddMinutes(-20), userId: 2),
                CreatePH(9.0, DateTime.UtcNow.AddMinutes(-10), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.getLastHours(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<PH>>().Subject;

            list.Should().HaveCount(2);
            list.Should().OnlyContain(x => x.userId == 1);
        }

        [Fact]
        public async Task mostRecent_Unauthorized_ReturnsUnauthorized()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext, "user", "");

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task mostRecent_DeviceNotFound_ReturnsNotFound()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext);

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task mostRecent_NoPHForDevice_ReturnsNotFound()
        {
            var dbContext = GetInMemoryDbContext();
            dbContext.devices.Add(CreateDevice(1, 1));
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task mostRecent_ReturnsMostRecentForSpecificDevice()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.Add(CreateDevice(1, 1));
            dbContext.pHs.AddRange(
                CreatePH(7.1, DateTime.UtcNow.AddMinutes(-20), userId: 1, deviceId: 1),
                CreatePH(8.4, DateTime.UtcNow.AddMinutes(-5), userId: 1, deviceId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var ph = ok.Value.Should().BeOfType<PH>().Subject;

            ph.value.Should().Be(8.4);
            ph.deviceId.Should().Be(1);
        }

        [Fact]
        public async Task mostRecent_FiltersByDevice()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.AddRange(
                CreateDevice(1, 1),
                CreateDevice(2, 1)
            );

            dbContext.pHs.AddRange(
                CreatePH(7.0, DateTime.UtcNow.AddMinutes(-30), userId: 1, deviceId: 1),
                CreatePH(9.9, DateTime.UtcNow.AddMinutes(-1), userId: 1, deviceId: 2)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var ph = ok.Value.Should().BeOfType<PH>().Subject;

            ph.deviceId.Should().Be(1);
            ph.value.Should().Be(7.0);
        }

        [Fact]
        public async Task mostRecent_FiltersByOwnedDevice()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.Add(CreateDevice(1, 2));
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task getMostRecent_MissingUserIdClaim_ReturnsUnauthorized()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext, "user", "");

            var result = await controller.getMostRecent();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getAll_MissingUserIdClaim_ReturnsUnauthorized()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext, "user", "");

            var result = await controller.getAll();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getLastHours_MissingUserIdClaim_ReturnsUnauthorized()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext, "user", "");

            var result = await controller.getLastHours(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getLastHours_ZeroHours_ReturnsOnlyCurrentOrNewer()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.pHs.AddRange(
                CreatePH(7.0, DateTime.UtcNow.AddMinutes(-1), userId: 1),
                CreatePH(8.0, DateTime.UtcNow.AddMinutes(1), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getLastHours(0);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<PH>>().Subject;

            list.Should().HaveCount(1);
            list.First().value.Should().Be(8.0);
        }

        [Fact]
        public async Task getLastHours_ReturnsOrderedResults()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.pHs.AddRange(
                CreatePH(8.0, DateTime.UtcNow.AddMinutes(-10), userId: 1),
                CreatePH(7.0, DateTime.UtcNow.AddMinutes(-30), userId: 1),
                CreatePH(9.0, DateTime.UtcNow.AddMinutes(-5), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getLastHours(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<PH>>().Subject;

            list.Should().HaveCount(3);
            list[0].value.Should().Be(7.0);
            list[1].value.Should().Be(8.0);
            list[2].value.Should().Be(9.0);
        }

        [Fact]
        public async Task mostRecent_MissingUserIdClaim_ReturnsUnauthorized()
        {
            var dbContext = GetInMemoryDbContext();
            var controller = GetController(dbContext, "user", "");

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task mostRecent_IgnoresOtherUsersPhOnOwnedDevice()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.Add(CreateDevice(1, 1));
            dbContext.pHs.AddRange(
                CreatePH(7.0, DateTime.UtcNow.AddMinutes(-10), userId: 2, deviceId: 1),
                CreatePH(8.5, DateTime.UtcNow.AddMinutes(-5), userId: 1, deviceId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var ph = ok.Value.Should().BeOfType<PH>().Subject;

            ph.userId.Should().Be(1);
            ph.value.Should().Be(8.5);
        }

        [Fact]
        public async Task mostRecent_OwnedDeviceButOnlyOtherUsersPh_ReturnsNotFound()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.Add(CreateDevice(1, 1));
            dbContext.pHs.Add(
                CreatePH(7.0, DateTime.UtcNow.AddMinutes(-10), userId: 2, deviceId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task mostRecent_SharedUser_CanAccessOwnersMostRecentPh()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.Add(CreateDevice(1, 999));

            dbContext.deviceUsers.Add(new DeviceUser
            {
                deviceId = 1,
                userId = 1,
                type = FISHTANKAPI.Enums.DeviceUserType.Shared
            });

            dbContext.pHs.AddRange(
                CreatePH(7.2, DateTime.UtcNow.AddMinutes(-10), userId: 999, deviceId: 1),
                CreatePH(8.6, DateTime.UtcNow.AddMinutes(-1), userId: 999, deviceId: 1)
            );

            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var ph = ok.Value.Should().BeOfType<PH>().Subject;

            ph.userId.Should().Be(999);   // owner's reading
            ph.deviceId.Should().Be(1);
            ph.value.Should().Be(8.6);
        }
    }
}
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
    public class TurbControllerTests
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

        private TurbController GetController(AppDbContext db, string tokenType = "user", string userId = "1")
        {
            var controller = new TurbController(db);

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

        private Turb CreateTurb(
            double value,
            DateTime timestamp,
            int userId = 1,
            int deviceId = 1)
        {
            return new Turb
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
            dbContext.turbs.AddRange(
                CreateTurb(1.2, DateTime.UtcNow.AddMinutes(-10)),
                CreateTurb(2.3, DateTime.UtcNow)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getMostRecent();

            var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
            var returned = okResult.Value.Should().BeOfType<Turb>().Subject;
            returned.value.Should().Be(2.3);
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
        public async Task getMostRecent_NoTurb_ReturnsNotFound()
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

            dbContext.turbs.AddRange(
                CreateTurb(9.9, DateTime.UtcNow.AddMinutes(-1), userId: 2),
                CreateTurb(2.5, DateTime.UtcNow.AddMinutes(-5), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.getMostRecent();

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var turb = ok.Value.Should().BeOfType<Turb>().Subject;

            turb.userId.Should().Be(1);
            turb.value.Should().Be(2.5);
        }

        [Fact]
        public async Task getAllInOrder()
        {
            var dbContext = GetInMemoryDbContext();
            dbContext.turbs.AddRange(
                CreateTurb(1.0, DateTime.UtcNow.AddMinutes(-30)),
                CreateTurb(1.3, DateTime.UtcNow.AddMinutes(-20)),
                CreateTurb(1.8, DateTime.UtcNow.AddMinutes(-10))
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getAll();

            var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = okResult.Value.Should().BeAssignableTo<List<Turb>>().Subject;

            list.Should().HaveCount(3);
            list.First().value.Should().Be(1.0);
            list.Last().value.Should().Be(1.8);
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
            var list = ok.Value.Should().BeAssignableTo<List<Turb>>().Subject;

            list.Should().BeEmpty();
        }

        [Fact]
        public async Task getAll_FiltersByUser()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.turbs.AddRange(
                CreateTurb(1.0, DateTime.UtcNow.AddMinutes(-30), userId: 1),
                CreateTurb(9.0, DateTime.UtcNow.AddMinutes(-20), userId: 2),
                CreateTurb(2.0, DateTime.UtcNow.AddMinutes(-10), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.getAll();

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<Turb>>().Subject;

            list.Should().HaveCount(2);
            list.Should().OnlyContain(x => x.userId == 1);
        }

        [Fact]
        public async Task GetLastHours()
        {
            var dbContext = GetInMemoryDbContext();
            dbContext.turbs.AddRange(
                CreateTurb(6.5, DateTime.UtcNow.AddHours(-5)),
                CreateTurb(7.2, DateTime.UtcNow.AddHours(-1)),
                CreateTurb(8.0, DateTime.UtcNow)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getLastHours(2);

            var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
            var returnedList = okResult.Value.Should().BeAssignableTo<List<Turb>>().Subject;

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
            dbContext.turbs.Add(CreateTurb(1.0, DateTime.UtcNow.AddHours(-10)));
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getLastHours(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<Turb>>().Subject;

            list.Should().BeEmpty();
        }

        [Fact]
        public async Task getLastHours_FiltersByUser()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.turbs.AddRange(
                CreateTurb(1.0, DateTime.UtcNow.AddMinutes(-30), userId: 1),
                CreateTurb(9.0, DateTime.UtcNow.AddMinutes(-20), userId: 2),
                CreateTurb(2.0, DateTime.UtcNow.AddMinutes(-10), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.getLastHours(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<Turb>>().Subject;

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
        public async Task mostRecent_NoTurbForDevice_ReturnsNotFound()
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
            dbContext.turbs.AddRange(
                CreateTurb(1.1, DateTime.UtcNow.AddMinutes(-20), userId: 1, deviceId: 1),
                CreateTurb(2.4, DateTime.UtcNow.AddMinutes(-5), userId: 1, deviceId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var turb = ok.Value.Should().BeOfType<Turb>().Subject;

            turb.value.Should().Be(2.4);
            turb.deviceId.Should().Be(1);
        }

        [Fact]
        public async Task mostRecent_FiltersByDevice()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.AddRange(
                CreateDevice(1, 1),
                CreateDevice(2, 1)
            );

            dbContext.turbs.AddRange(
                CreateTurb(1.0, DateTime.UtcNow.AddMinutes(-30), userId: 1, deviceId: 1),
                CreateTurb(9.9, DateTime.UtcNow.AddMinutes(-1), userId: 1, deviceId: 2)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var turb = ok.Value.Should().BeOfType<Turb>().Subject;

            turb.deviceId.Should().Be(1);
            turb.value.Should().Be(1.0);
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

            dbContext.turbs.AddRange(
                CreateTurb(1.0, DateTime.UtcNow.AddMinutes(-1), userId: 1),
                CreateTurb(2.0, DateTime.UtcNow.AddMinutes(1), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getLastHours(0);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<Turb>>().Subject;

            list.Should().HaveCount(1);
            list.First().value.Should().Be(2.0);
        }

        [Fact]
        public async Task getLastHours_ReturnsOrderedResults()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.turbs.AddRange(
                CreateTurb(2.0, DateTime.UtcNow.AddMinutes(-10), userId: 1),
                CreateTurb(1.0, DateTime.UtcNow.AddMinutes(-30), userId: 1),
                CreateTurb(3.0, DateTime.UtcNow.AddMinutes(-5), userId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext);

            var result = await controller.getLastHours(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<Turb>>().Subject;

            list.Should().HaveCount(3);
            list[0].value.Should().Be(1.0);
            list[1].value.Should().Be(2.0);
            list[2].value.Should().Be(3.0);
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
        public async Task mostRecent_IgnoresOtherUsersTurbOnOwnedDevice()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.Add(CreateDevice(1, 1));
            dbContext.turbs.AddRange(
                CreateTurb(1.0, DateTime.UtcNow.AddMinutes(-10), userId: 2, deviceId: 1),
                CreateTurb(2.5, DateTime.UtcNow.AddMinutes(-5), userId: 1, deviceId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var turb = ok.Value.Should().BeOfType<Turb>().Subject;

            turb.userId.Should().Be(1);
            turb.value.Should().Be(2.5);
        }

        [Fact]
        public async Task mostRecent_OwnedDeviceButOnlyOtherUsersTurb_ReturnsNotFound()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.Add(CreateDevice(1, 1));
            dbContext.turbs.Add(
                CreateTurb(1.0, DateTime.UtcNow.AddMinutes(-10), userId: 2, deviceId: 1)
            );
            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task mostRecent_SharedUser_CanAccessOwnersMostRecentTurb()
        {
            var dbContext = GetInMemoryDbContext();

            dbContext.devices.Add(CreateDevice(1, 999));

            dbContext.deviceUsers.Add(new DeviceUser
            {
                deviceId = 1,
                userId = 1,
                type = FISHTANKAPI.Enums.DeviceUserType.Shared
            });

            dbContext.turbs.AddRange(
                CreateTurb(1.4, DateTime.UtcNow.AddMinutes(-10), userId: 999, deviceId: 1),
                CreateTurb(2.8, DateTime.UtcNow.AddMinutes(-1), userId: 999, deviceId: 1)
            );

            await dbContext.SaveChangesAsync();

            var controller = GetController(dbContext, "user", "1");

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var turb = ok.Value.Should().BeOfType<Turb>().Subject;

            turb.userId.Should().Be(999);   // owner's reading
            turb.deviceId.Should().Be(1);
            turb.value.Should().Be(2.8);
        }
    }
}
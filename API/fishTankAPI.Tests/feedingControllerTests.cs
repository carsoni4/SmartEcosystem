using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using FISHTANKAPI.Controllers;
using FISHTANKAPI.Data;
using FISHTANKAPI.models;
using Xunit;

namespace FISHTANKAPI.Tests.Controllers
{
    public class FeedingControllerTests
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

        private feedController CreateUserController(AppDbContext db, string? userId = "1")
        {
            var controller = new feedController(db);

            var claims = new List<Claim>();
            if (userId != null)
                claims.Add(new Claim("userId", userId));
            claims.Add(new Claim("tokenType", "user"));

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
                }
            };

            return controller;
        }

        private feedController CreateDeviceController(AppDbContext db, string? deviceId = "1")
        {
            var controller = new feedController(db);

            var claims = new List<Claim>();
            if (deviceId != null)
                claims.Add(new Claim("deviceId", deviceId));
            claims.Add(new Claim("tokenType", "device"));

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
                }
            };

            return controller;
        }

        private static Device CreateDevice(int deviceId = 1, int userId = 1)
        {
            return new Device
            {
                deviceId = deviceId,
                userId = userId,
                deviceName = $"Tank-{deviceId}",
                tokenId = Guid.NewGuid().ToString(),
                isActive = true,
                createdAt = DateTime.UtcNow
            };
        }

        private static Feed CreateFeed(int id = 1, int interval = 8, int rotations = 2, int deviceId = 1)
        {
            return new Feed
            {
                id = id,
                interval = interval,
                rotations = rotations,
                deviceId = deviceId
            };
        }

        [Fact]
        public async Task updateFeed_MissingUserId_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = CreateUserController(db, userId: null);

            var result = await controller.updateFeed(CreateFeed());

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task updateFeed_UserDoesNotOwnDevice_ReturnsForbid()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(CreateDevice(deviceId: 1, userId: 99));
            await db.SaveChangesAsync();

            var controller = CreateUserController(db, userId: "1");

            var result = await controller.updateFeed(CreateFeed(deviceId: 1));

            result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task updateFeed_NoExistingFeed_CreatesFeed()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(CreateDevice(deviceId: 1, userId: 1));
            await db.SaveChangesAsync();

            var controller = CreateUserController(db);

            var result = await controller.updateFeed(CreateFeed(interval: 12, rotations: 5, deviceId: 1));

            result.Should().BeOfType<OkObjectResult>();

            db.feeds.Should().ContainSingle();

            var saved = await db.feeds.SingleAsync();

            saved.interval.Should().Be(12);
            saved.rotations.Should().BeGreaterThan(0);
            saved.deviceId.Should().Be(1);
        }

        [Fact]
        public async Task updateFeed_ExistingFeed_UpdatesFeed()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(CreateDevice(deviceId: 1, userId: 1));
            db.feeds.Add(CreateFeed(id: 1, interval: 4, rotations: 1, deviceId: 1));
            await db.SaveChangesAsync();

            var controller = CreateUserController(db);

            var result = await controller.updateFeed(CreateFeed(id: 99, interval: 20, rotations: 7, deviceId: 1));

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var feed = ok.Value.Should().BeOfType<Feed>().Subject;

            feed.id.Should().Be(1); // existing row updated, not replaced
            feed.interval.Should().Be(20);
            feed.rotations.Should().Be(7);
            feed.deviceId.Should().Be(1);

            db.feeds.Should().ContainSingle();
        }

        [Fact]
        public async Task getFeedForUser_MissingUserId_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = CreateUserController(db, userId: null);

            var result = await controller.getFeedForUser(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getFeedForUser_DeviceNotOwned_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(CreateDevice(deviceId: 1, userId: 99));
            await db.SaveChangesAsync();

            var controller = CreateUserController(db, userId: "1");

            var result = await controller.getFeedForUser(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task getFeedForUser_NoFeed_CreatesDefaultFeed()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(CreateDevice(deviceId: 1, userId: 1));
            await db.SaveChangesAsync();

            var controller = CreateUserController(db);

            var result = await controller.getFeedForUser(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var feed = ok.Value.Should().BeOfType<Feed>().Subject;

            feed.deviceId.Should().Be(1);
            feed.interval.Should().Be(0);
            feed.rotations.Should().Be(0);

            db.feeds.Should().ContainSingle();
        }

        [Fact]
        public async Task getFeedForUser_ExistingFeed_ReturnsFeed()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(CreateDevice(deviceId: 1, userId: 1));
            db.feeds.Add(CreateFeed(id: 2, interval: 15, rotations: 3, deviceId: 1));
            await db.SaveChangesAsync();

            var controller = CreateUserController(db);

            var result = await controller.getFeedForUser(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var feed = ok.Value.Should().BeOfType<Feed>().Subject;

            feed.id.Should().Be(2);
            feed.interval.Should().Be(15);
            feed.rotations.Should().Be(3);
        }

        [Fact]
        public async Task getFeedInfo_MissingDeviceId_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = CreateDeviceController(db, deviceId: null);

            var result = await controller.getFeedInfo(2, 10);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getFeedInfo_NoFeed_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = CreateDeviceController(db, deviceId: "1");

            var result = await controller.getFeedInfo(2, 10);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task getFeedInfo_InitializesUnsetValues()
        {
            var db = GetInMemoryDbContext();
            db.feeds.Add(CreateFeed(id: 1, interval: -1, rotations: -1, deviceId: 1));
            await db.SaveChangesAsync();

            var controller = CreateDeviceController(db, deviceId: "1");

            var result = await controller.getFeedInfo(4, 12);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var feed = ok.Value.Should().BeOfType<Feed>().Subject;

            feed.interval.Should().Be(12);
            feed.rotations.Should().Be(4);
        }

        [Fact]
        public async Task getFeedInfo_DoesNotOverwriteExistingValues()
        {
            var db = GetInMemoryDbContext();
            db.feeds.Add(CreateFeed(id: 1, interval: 30, rotations: 9, deviceId: 1));
            await db.SaveChangesAsync();

            var controller = CreateDeviceController(db, deviceId: "1");

            var result = await controller.getFeedInfo(4, 12);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var feed = ok.Value.Should().BeOfType<Feed>().Subject;

            feed.interval.Should().Be(30);
            feed.rotations.Should().Be(9);
        }
    }
}
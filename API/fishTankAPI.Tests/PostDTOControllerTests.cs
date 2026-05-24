using System;
using System.Linq;
using System.Threading.Tasks;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Controllers;
using FISHTANKAPI.Data;
using FISHTANKAPI.DTO;
using FISHTANKAPI.models;

namespace FISHTANKAPI.Tests.Controllers
{
    public class PostDTOControllerTests
    {
        private AppDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            return new AppDbContext(options);
        }

        private postController GetController(
            AppDbContext db,
            string tokenType = "user",
            string userId = "1",
            string deviceUserId = "1",
            string deviceId = "1")
        {
            var controller = new postController(db);

            var claims = new List<Claim>
            {
                new Claim("tokenType", tokenType),
                new Claim("username", "TestUser")
            };

            if (!string.IsNullOrWhiteSpace(userId))
                claims.Add(new Claim("userId", userId));

            if (!string.IsNullOrWhiteSpace(deviceUserId))
                claims.Add(new Claim("deviceUserId", deviceUserId));

            if (!string.IsNullOrWhiteSpace(deviceId))
                claims.Add(new Claim("deviceId", deviceId));

            var user = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "TestAuth"));

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            };

            return controller;
        }

        private void AddReadingSet(AppDbContext context, DateTime timestamp, int userId = 1, int deviceId = 1,
            double ph = 7.0, double turb = 3.0, double oxy = 8.0, double temp = 20.0)
        {
            context.pHs.Add(new PH { value = ph, timestamp = timestamp, userId = userId, deviceId = deviceId });
            context.turbs.Add(new Turb { value = turb, timestamp = timestamp, userId = userId, deviceId = deviceId });
            context.oxygens.Add(new Oxygen { value = oxy, timestamp = timestamp, userId = userId, deviceId = deviceId });
            context.temperatures.Add(new Temperature { value = temp, timestamp = timestamp, userId = userId, deviceId = deviceId });
        }

        [Fact]
        public async Task Post_AddsValuesToDatabase_ReturnsOk()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context, tokenType: "device");

            var dto = new postDTO
            {
                phValue = 7.2,
                turbValue = 3.5,
                oxygenValue = 8.1,
                tempValue = 22.5
            };

            var result = await controller.Post(dto);

            result.Should().BeOfType<OkObjectResult>()
                .Which.Value.Should().Be("Values received");

            context.pHs.Should().ContainSingle();
            context.turbs.Should().ContainSingle();
            context.oxygens.Should().ContainSingle();
            context.temperatures.Should().ContainSingle();
        }

        [Fact]
        public async Task Post_MissingDeviceId_ReturnsUnauthorized()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context, tokenType: "device", deviceId: "");

            var dto = new postDTO();

            var result = await controller.Post(dto);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task Post_UsesUnifiedTimestampAcrossAllSensors()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context, tokenType: "device");

            var dto = new postDTO
            {
                phValue = 7.2,
                turbValue = 3.5,
                oxygenValue = 8.1,
                tempValue = 22.5
            };

            await controller.Post(dto);

            var ph = await context.pHs.FirstAsync();
            var turb = await context.turbs.FirstAsync();
            var oxy = await context.oxygens.FirstAsync();
            var temp = await context.temperatures.FirstAsync();

            ph.timestamp.Should().Be(turb.timestamp);
            turb.timestamp.Should().Be(oxy.timestamp);
            oxy.timestamp.Should().Be(temp.timestamp);
        }

        [Fact]
        public async Task GetLastReadings_WorksWithoutChangingDTO()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context);

            for (int i = 0; i < 5; i++)
            {
                AddReadingSet(
                    context,
                    DateTime.UtcNow.AddMinutes(-i),
                    ph: 7 + i * 0.1,
                    turb: 3 + i * 0.5,
                    oxy: 8 + i * 0.2,
                    temp: 20 + i);
            }
            await context.SaveChangesAsync();

            var result = await controller.GetLastHours(3);

            var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(okResult.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            readings.Should().HaveCount(3);
        }

        [Fact]
        public async Task GetLastReadings_Unauthorized_ReturnsUnauthorized()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context, userId: "");

            var result = await controller.GetLastHours(3);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task GetLastReadings_EmptyDatabase_ReturnsOkEmpty()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context);

            var result = await controller.GetLastHours(3);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            readings.Should().BeEmpty();
        }

        [Fact]
        public async Task GetLastReadings_FiltersByUser()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context, userId: "1");

            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-1), userId: 1, ph: 7.0);
            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-2), userId: 2, ph: 9.9);
            await context.SaveChangesAsync();

            var result = await controller.GetLastHours(5);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            readings.Should().HaveCount(1);
        }

        [Fact]
        public async Task GetLastReadings_MergesSparseSensorData()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context);

            var ts = DateTime.UtcNow;

            context.pHs.Add(new PH { value = 7.1, timestamp = ts, userId = 1, deviceId = 1 });
            context.temperatures.Add(new Temperature { value = 22.0, timestamp = ts, userId = 1, deviceId = 1 });
            await context.SaveChangesAsync();

            var result = await controller.GetLastHours(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var row = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().First();

            row.GetProperty("phValue").GetDouble().Should().Be(7.1);
            row.GetProperty("tempValue").GetDouble().Should().Be(22.0);
            row.GetProperty("turbValue").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
            row.GetProperty("oxygenValue").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        }

        [Fact]
        public async Task lastReadings_Unauthorized_ReturnsUnauthorized()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context, userId: "");

            var result = await controller.lastReadings(1, 3);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task lastReadings_EmptyDatabase_ReturnsOkEmpty()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context);

            var result = await controller.lastReadings(1, 3);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            readings.Should().BeEmpty();
        }

        [Fact]
        public async Task lastReadings_FiltersByDevice()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context);

            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-1), userId: 1, deviceId: 1, ph: 7.0);
            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-2), userId: 1, deviceId: 2, ph: 9.9);
            await context.SaveChangesAsync();

            var result = await controller.lastReadings(1, 5);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            readings.Should().HaveCount(1);
            readings[0].GetProperty("phValue").GetDouble().Should().Be(7.0);
        }

        [Fact]
        public async Task lastReadings_RespectsCountLimit()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context);

            for (int i = 0; i < 5; i++)
                AddReadingSet(context, DateTime.UtcNow.AddMinutes(-i), userId: 1, deviceId: 1, ph: 7 + i);

            await context.SaveChangesAsync();

            var result = await controller.lastReadings(1, 2);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            readings.Should().HaveCount(2);
        }

        [Fact]
        public async Task lastReadings_ReturnsAscendingOrder()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context);

            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-3), userId: 1, deviceId: 1);
            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-2), userId: 1, deviceId: 1);
            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-1), userId: 1, deviceId: 1);
            await context.SaveChangesAsync();

            var result = await controller.lastReadings(1, 3);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            DateTime? last = null;
            foreach (var r in readings)
            {
                var ts = r.GetProperty("timestamp").GetDateTime();
                if (last != null)
                    ts.Should().BeAfter(last.Value);
                last = ts;
            }
        }

        [Fact]
        public async Task Post_MissingUserIdClaim_ReturnsUnauthorized()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context, tokenType: "device", userId: "");

            var dto = new postDTO
            {
                phValue = 7.2,
                turbValue = 3.5,
                oxygenValue = 8.1,
                tempValue = 22.5
            };

            var result = await controller.Post(dto);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task lastReadings_DeviceOwnedByOtherUser_WithoutSharedAccess_ReturnsNotFound()
        {
            var context = GetInMemoryDbContext();

            context.devices.Add(new Device
            {
                deviceId = 1,
                userId = 999,
                deviceName = "Private Tank",
                isActive = true,
                tokenId = "t1",
                createdAt = DateTime.UtcNow
            });

            await context.SaveChangesAsync();

            var controller = GetController(context, userId: "1");

            var result = await controller.lastReadings(1, 3);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task lastReadings_SharedUser_CanAccessOwnersReadings()
        {
            var context = GetInMemoryDbContext();

            context.devices.Add(new Device
            {
                deviceId = 1,
                userId = 999,
                deviceName = "Shared Tank",
                isActive = true,
                tokenId = "t1",
                createdAt = DateTime.UtcNow
            });

            context.deviceUsers.Add(new DeviceUser
            {
                deviceId = 1,
                userId = 1,
                type = FISHTANKAPI.Enums.DeviceUserType.Shared
            });

            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-2), userId: 999, deviceId: 1, ph: 7.1);
            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-1), userId: 999, deviceId: 1, ph: 8.4);

            await context.SaveChangesAsync();

            var controller = GetController(context, userId: "1");

            var result = await controller.lastReadings(1, 5);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            readings.Should().HaveCount(2);
            readings.Last().GetProperty("phValue").GetDouble().Should().Be(8.4);
        }

        [Fact]
        public async Task lastReadings_DeviceOwnedByRequester_UsesOwnerBranch()
        {
            var context = GetInMemoryDbContext();

            context.devices.Add(new Device
            {
                deviceId = 1,
                userId = 1,
                deviceName = "Owned Tank",
                isActive = true,
                tokenId = "t1",
                createdAt = DateTime.UtcNow
            });

            AddReadingSet(context, DateTime.UtcNow.AddMinutes(-1), userId: 1, deviceId: 1, ph: 7.7);

            await context.SaveChangesAsync();

            var controller = GetController(context, userId: "1");

            var result = await controller.lastReadings(1, 5);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var readings = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            readings.Should().HaveCount(1);
            readings[0].GetProperty("phValue").GetDouble().Should().Be(7.7);
        }

        [Fact]
        public async Task lastReadings_MergesSparseSensorData_CoversAllNullBranches()
        {
            var context = GetInMemoryDbContext();
            var controller = GetController(context);

            var ts = DateTime.UtcNow;

            context.pHs.Add(new PH { value = 7.1, timestamp = ts, userId = 1, deviceId = 1 });
            context.temperatures.Add(new Temperature { value = 22.0, timestamp = ts, userId = 1, deviceId = 1 });

            await context.SaveChangesAsync();

            var result = await controller.lastReadings(1, 1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            var row = System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateArray().First();

            row.GetProperty("phValue").GetDouble().Should().Be(7.1);
            row.GetProperty("tempValue").GetDouble().Should().Be(22.0);
            row.GetProperty("turbValue").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
            row.GetProperty("oxygenValue").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        }
    }
}
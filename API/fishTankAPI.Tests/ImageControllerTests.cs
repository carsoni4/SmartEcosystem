using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Controllers;
using FISHTANKAPI.Data;
using FISHTANKAPI.models;
using System.Net;
using System.Security.Claims;
using Xunit;

namespace FISHTANKAPI.Tests.Controllers
{
    public class ImageControllerTests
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

        private imageController GetController(AppDbContext db, IHttpClientFactory? factory = null, string tokenType = "user", string userId = "1", string deviceId = "1")
        {
            factory ??= new FakeHttpClientFactory(new HttpClient(new FakeHttpMessageHandler()));

            var controller = new imageController(db, factory);

            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("userId", userId),
                new Claim("deviceId", deviceId),
                new Claim("tokenType", tokenType)
            }, "TestAuth"));

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            };

            return controller;
        }

        private Image CreateImage(int id = 1, int userId = 1, int deviceId = 1, string base64 = "abc")
        {
            return new Image
            {
                id = id,
                userId = userId,
                deviceId = deviceId,
                base64Image = base64,
                timestamp = DateTime.UtcNow,
                detections = 0
            };
        }

        private PlainImage CreatePlainImage(int id = 1, int userId = 1, string base64 = "abc")
        {
            return new PlainImage
            {
                id = id,
                userId = userId,
                base64Image = base64,
                timestamp = DateTime.UtcNow
            };
        }

        [Fact]
        public async Task uploadImage_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "user");

            var result = await controller.uploadImage();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task uploadImage_EmptyBody_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "device");

            controller.ControllerContext.HttpContext.Request.Body = new MemoryStream();

            var result = await controller.uploadImage();

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task uploadImage_SavesImage_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "device");

            controller.ControllerContext.HttpContext.Request.Body = new MemoryStream(new byte[] { 1, 2, 3 });

            var result = await controller.uploadImage();

            result.Should().BeOfType<OkObjectResult>();
            db.images.Should().ContainSingle();
            db.plainImages.Should().ContainSingle();
        }

        [Fact]
        public async Task updateImage_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            var result = await controller.updateImage(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task updateImage_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);

            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;

            var result = await controller.updateImage(1);

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task updateImage_Success_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Request.Body = new MemoryStream(new byte[] { 9, 9, 9 });

            var result = await controller.updateImage(1);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task getAll_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "device");

            var result = await controller.getAll();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getAll_ReturnsImages()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage());
            await db.SaveChangesAsync();

            var result = await GetController(db).getAll();

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task getAllPlain_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var result = await GetController(db).getAllPlain();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getAllPlain_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.plainImages.Add(CreatePlainImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Request.Headers["Authorization"] = "AdenSecretPassword";

            var result = await controller.getAllPlain();

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task getMostRecent_NotFound_ReturnsNotFound()
        {
            var result = await GetController(GetInMemoryDbContext()).getMostRecent();

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task getMostRecent_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage());
            await db.SaveChangesAsync();

            var result = await GetController(db).getMostRecent();

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task deletePlainImage_Unauthorized_ReturnsUnauthorized()
        {
            var result = await GetController(GetInMemoryDbContext()).deletePlainImage(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task deletePlainImage_Success_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.plainImages.Add(CreatePlainImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Request.Headers["Authorization"] = "AdenSecretPassword";

            var result = await controller.deletePlainImage(1);

            result.Should().BeOfType<OkObjectResult>();
            db.plainImages.Should().BeEmpty();
        }

        [Fact]
        public async Task DetectForTool_Unauthorized_ReturnsUnauthorized()
        {
            var result = await GetController(GetInMemoryDbContext()).DetectForTool(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task DetectForTool_ReturnsUpstreamStatus()
        {
            var db = GetInMemoryDbContext();
            var factory = new FakeHttpClientFactory(new HttpClient(new FakeHttpMessageHandler(HttpStatusCode.OK, "done")));
            var controller = GetController(db, factory);
            controller.ControllerContext.HttpContext.Request.Headers["Authorization"] = "AdenSecretPassword";

            var result = await controller.DetectForTool(1);

            result.Should().BeOfType<ObjectResult>()
                .Which.StatusCode.Should().Be(200);
        }

        [Fact]
        public async Task updateImage_EmptyBody_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Request.Body = new MemoryStream();

            var result = await controller.updateImage(1);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task getMostRecent_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "device");

            var result = await controller.getMostRecent();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task mostRecent_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "device");

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task mostRecent_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();

            var result = await GetController(db).mostRecent(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task mostRecent_ReturnsMostRecentForDevice()
        {
            var db = GetInMemoryDbContext();

            var oldImage = CreateImage(1, 1, 1, "old");
            oldImage.timestamp = DateTime.UtcNow.AddMinutes(-10);

            var newImage = CreateImage(2, 1, 1, "new");
            newImage.timestamp = DateTime.UtcNow;

            db.images.Add(oldImage);
            db.images.Add(newImage);
            await db.SaveChangesAsync();

            var result = await GetController(db).mostRecent(1);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task deletePlainImage_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Request.Headers["Authorization"] = "AdenSecretPassword";

            var result = await controller.deletePlainImage(1);

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task DetectForTool_HttpFailure_Returns502()
        {
            var db = GetInMemoryDbContext();
            var factory = new FakeHttpClientFactory(new HttpClient(new FakeHttpMessageHandler(throwError: true)));
            var controller = GetController(db, factory);
            controller.ControllerContext.HttpContext.Request.Headers["Authorization"] = "AdenSecretPassword";

            var result = await controller.DetectForTool(1);

            result.Should().BeOfType<ObjectResult>()
                .Which.StatusCode.Should().Be(502);
        }

        [Fact]
        public async Task getPlainById_Unauthorized_ReturnsUnauthorized()
        {
            var result = await GetController(GetInMemoryDbContext()).getPlainById(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getPlainById_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;

            var result = await controller.getPlainById(1);

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task getPlainById_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.plainImages.Add(CreatePlainImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;

            var result = await controller.getPlainById(1);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task getById_Unauthorized_ReturnsUnauthorized()
        {
            var result = await GetController(GetInMemoryDbContext()).getById(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getById_NotFound_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;

            var result = await controller.getById(1);

            result.Should().BeOfType<NotFoundObjectResult>();
        }

        [Fact]
        public async Task getById_ReturnsOk()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;

            var result = await controller.getById(1);

            result.Should().BeOfType<OkObjectResult>();
        }

        [Fact]
        public async Task getAll_EmptyDatabase_ReturnsOkEmptyList()
        {
            var db = GetInMemoryDbContext();

            var result = await GetController(db).getAll();

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<Image>>().Subject;

            list.Should().BeEmpty();
        }

        [Fact]
        public async Task getAllPlain_EmptyDatabase_ReturnsOkEmptyList()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Request.Headers["Authorization"] = "AdenSecretPassword";

            var result = await controller.getAllPlain();

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<PlainImage>>().Subject;

            list.Should().BeEmpty();
        }

        [Fact]
        public async Task DetectForTool_Upstream404_Returns404()
        {
            var db = GetInMemoryDbContext();
            var factory = new FakeHttpClientFactory(
                new HttpClient(new FakeHttpMessageHandler(HttpStatusCode.NotFound, "missing"))
            );

            var controller = GetController(db, factory);
            controller.ControllerContext.HttpContext.Request.Headers["Authorization"] = "AdenSecretPassword";

            var result = await controller.DetectForTool(1);

            result.Should().BeOfType<ObjectResult>()
                .Which.StatusCode.Should().Be(404);
        }

        [Fact]
        public async Task mostRecent_ReturnsNewestImageForDevice()
        {
            var db = GetInMemoryDbContext();

            var oldImage = CreateImage(1, 1, 1, "old");
            oldImage.timestamp = DateTime.UtcNow.AddMinutes(-10);

            var newImage = CreateImage(2, 1, 1, "new");
            newImage.timestamp = DateTime.UtcNow;

            db.images.Add(oldImage);
            db.images.Add(newImage);
            await db.SaveChangesAsync();

            var result = await GetController(db).mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var image = ok.Value.Should().BeOfType<Image>().Subject;

            image.id.Should().Be(2);
        }

        [Fact]
        public async Task uploadImage_MissingDeviceUserId_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "device");

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim("deviceId", "1"),
                        new Claim("tokenType", "device")
                    }, "TestAuth"))
                }
            };

            var result = await controller.uploadImage();

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task uploadImage_NullBody_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "device");

            controller.ControllerContext.HttpContext.Request.Body = Stream.Null;
            controller.ControllerContext.HttpContext.Request.ContentLength = null;

            var result = await controller.uploadImage();

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task uploadImage_DetectorThrows_StillReturnsOkAndSavesImage()
        {
            var db = GetInMemoryDbContext();
            var factory = new FakeHttpClientFactory(new HttpClient(new FakeHttpMessageHandler(throwError: true)));
            var controller = GetController(db, factory, tokenType: "device");

            controller.ControllerContext.HttpContext.Request.Body = new MemoryStream(new byte[] { 1, 2, 3 });

            var result = await controller.uploadImage();

            result.Should().BeOfType<OkObjectResult>();
            db.images.Should().ContainSingle();
            db.plainImages.Should().ContainSingle();
        }

        [Fact]
        public async Task updateImage_NullBody_ReturnsBadRequest()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Request.Body = Stream.Null;
            controller.ControllerContext.HttpContext.Request.ContentLength = null;

            var result = await controller.updateImage(1);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task updateImage_RemoteIpNull_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = null;

            var result = await controller.updateImage(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getPlainById_DifferentIps_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            db.plainImages.Add(CreatePlainImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Parse("127.0.0.1");
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("127.0.0.2");

            var result = await controller.getPlainById(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getById_DifferentIps_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage());
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Parse("127.0.0.1");
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("127.0.0.2");

            var result = await controller.getById(1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task updateImage_WithValidDetectionsHeader_UpdatesDetections()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage(id: 1, userId: 1, deviceId: 1, base64: "old"));
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Request.Body = new MemoryStream(new byte[] { 7, 7, 7 });
            controller.ControllerContext.HttpContext.Request.Headers["X-Detections"] = "42";

            var result = await controller.updateImage(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            ok.Value.Should().NotBeNull();

            var saved = await db.images.FirstAsync(i => i.id == 1);
            saved.detections.Should().Be(42);
        }

        [Fact]
        public async Task updateImage_WithInvalidDetectionsHeader_DoesNotUpdateDetections()
        {
            var db = GetInMemoryDbContext();
            db.images.Add(CreateImage(id: 1, userId: 1, deviceId: 1, base64: "old"));
            await db.SaveChangesAsync();

            var controller = GetController(db);
            controller.ControllerContext.HttpContext.Connection.LocalIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
            controller.ControllerContext.HttpContext.Request.Body = new MemoryStream(new byte[] { 7, 7, 7 });
            controller.ControllerContext.HttpContext.Request.Headers["X-Detections"] = "not-an-int";

            var result = await controller.updateImage(1);

            result.Should().BeOfType<OkObjectResult>();

            var saved = await db.images.FirstAsync(i => i.id == 1);
            saved.detections.Should().Be(0); // unchanged
        }

        [Fact]
        public async Task getByPage_Unauthorized_ReturnsUnauthorized()
        {
            var db = GetInMemoryDbContext();
            var controller = GetController(db, tokenType: "device");

            var result = await controller.getByPage(1, 1);

            result.Should().BeOfType<UnauthorizedResult>();
        }

        [Fact]
        public async Task getByPage_DeviceNotOwned_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(new Device
            {
                deviceId = 1,
                userId = 999,
                deviceName = "Other Tank",
                tokenId = Guid.NewGuid().ToString(),
                isActive = true,
                createdAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.getByPage(1, 1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task getByPage_NoImages_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(new Device
            {
                deviceId = 1,
                userId = 1,
                deviceName = "Tank",
                tokenId = Guid.NewGuid().ToString(),
                isActive = true,
                createdAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.getByPage(1, 1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task getByPage_ReturnsPagedImages()
        {
            var db = GetInMemoryDbContext();
            db.devices.Add(new Device
            {
                deviceId = 1,
                userId = 1,
                deviceName = "Tank",
                tokenId = Guid.NewGuid().ToString(),
                isActive = true,
                createdAt = DateTime.UtcNow
            });

            for (int i = 1; i <= 12; i++)
            {
                db.images.Add(CreateImage(id: i, userId: 1, deviceId: 1, base64: $"img-{i}"));
            }

            await db.SaveChangesAsync();

            var controller = GetController(db);

            var result = await controller.getByPage(1, 1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var list = ok.Value.Should().BeAssignableTo<List<Image>>().Subject;

            list.Should().HaveCount(10);
        }

        [Fact]
        public async Task mostRecent_DeviceExists_UserHasNoAccess_ReturnsNotFound()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(new Device
            {
                deviceId = 1,
                userId = 999,
                deviceName = "Private Tank",
                tokenId = Guid.NewGuid().ToString(),
                isActive = true,
                createdAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var controller = GetController(db, userId: "1");

            var result = await controller.mostRecent(1);

            result.Should().BeOfType<NotFoundResult>();
        }

        [Fact]
        public async Task mostRecent_SharedUser_CanAccessOwnersMostRecentImage()
        {
            var db = GetInMemoryDbContext();

            db.devices.Add(new Device
            {
                deviceId = 1,
                userId = 999,
                deviceName = "Shared Tank",
                tokenId = Guid.NewGuid().ToString(),
                isActive = true,
                createdAt = DateTime.UtcNow
            });

            db.deviceUsers.Add(new DeviceUser
            {
                deviceId = 1,
                userId = 1,
                type = FISHTANKAPI.Enums.DeviceUserType.Shared
            });

            var sharedImage = CreateImage(id: 10, userId: 999, deviceId: 1, base64: "shared");
            sharedImage.timestamp = DateTime.UtcNow;
            db.images.Add(sharedImage);

            await db.SaveChangesAsync();

            var controller = GetController(db, userId: "1");

            var result = await controller.mostRecent(1);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var image = ok.Value.Should().BeOfType<Image>().Subject;

            image.id.Should().Be(10);
            image.userId.Should().Be(999); // owner's image
        }

        [Fact]
        public async Task uploadImage_DetectorReturnsNonSuccess_StillReturnsOk()
        {
            var db = GetInMemoryDbContext();
            var factory = new FakeHttpClientFactory(
                new HttpClient(new FakeHttpMessageHandler(HttpStatusCode.InternalServerError, "python failed"))
            );

            var controller = GetController(db, factory, tokenType: "device");
            controller.ControllerContext.HttpContext.Request.Body = new MemoryStream(new byte[] { 1, 2, 3 });

            var result = await controller.uploadImage();

            result.Should().BeOfType<OkObjectResult>();
            db.images.Should().ContainSingle();
        }
    }

    internal class FakeHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;

        public FakeHttpClientFactory(HttpClient client)
        {
            _client = client;
        }

        public HttpClient CreateClient(string name = "") => _client;
    }

    internal class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;
        private readonly bool _throw;

        public FakeHttpMessageHandler(HttpStatusCode status = HttpStatusCode.OK, string body = "ok", bool throwError = false)
        {
            _status = status;
            _body = body;
            _throw = throwError;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_throw)
                throw new HttpRequestException("fail");

            return Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_body)
            });
        }
        
    }
}
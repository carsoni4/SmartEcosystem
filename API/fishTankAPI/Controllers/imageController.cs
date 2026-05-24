using Microsoft.AspNetCore.Mvc;
using FISHTANKAPI.models;
using FISHTANKAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using FISHTANKAPI.Helper;
using FISHTANKAPI.Enums;

namespace FISHTANKAPI.Controllers
{
    [ApiController]
    [Route("api/image")]
    public class imageController : ApiControllerHelper
    {
        private readonly AppDbContext _database;
        private readonly IHttpClientFactory _httpClientFactory;

        public imageController(AppDbContext database, IHttpClientFactory httpClientFactory)
        {
            _database = database;
            _httpClientFactory = httpClientFactory;
        }

        #region POST Requests

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> uploadImage()
        {
            Console.WriteLine("Starting Image Upload");

            var deviceId = GetDeviceId();
            if (deviceId == null)
            {
                Console.WriteLine("No Device ID");
                return Unauthorized();
            }

            var userId = GetDeviceUserId();
            if (userId == null)
            {
                Console.WriteLine("No UserID");
                return Unauthorized();
            }

            if (Request.Body == null)
                return BadRequest("No Image Data");

            using var ms = new MemoryStream();
            await Request.Body.CopyToAsync(ms);
            var jpegBytes = ms.ToArray();

            if (jpegBytes.Length == 0)
                return BadRequest("Empty Image");

            string base64 = Convert.ToBase64String(jpegBytes);

            var image = new Image
            {
                base64Image = base64,
                timestamp = DateTime.UtcNow,
                userId = userId.Value,
                deviceId = deviceId.Value,
                detections = -1
            };

            var plainImage = new PlainImage
            {
                base64Image = base64,
                timestamp = DateTime.UtcNow,
                userId = userId.Value
            };

            _database.plainImages.Add(plainImage);
            _database.images.Add(image);
            await _database.SaveChangesAsync();

            try
            {
                await CallPythonDetectorAsync(image.id);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error Calling AI, Image Should Still Be Saved: " + ex.Message);
            }

            return Ok(new { message = "Image Saved", id = image.id });
        }

        #endregion

        #region PUT Requests

        [HttpPut("{id:int}")]
        public async Task<IActionResult> updateImage(int id)
        {
            if (HttpContext.Connection.LocalIpAddress == null ||
                HttpContext.Connection.RemoteIpAddress == null ||
                !HttpContext.Connection.LocalIpAddress.Equals(HttpContext.Connection.RemoteIpAddress))
            {
                return Unauthorized();
            }

            var img = await _database.images.FirstOrDefaultAsync(i => i.id == id);
            if (img == null)
                return NotFound("Image not found");

            if (Request.Body == null)
                return BadRequest("No Image Data");

            using var ms = new MemoryStream();
            await Request.Body.CopyToAsync(ms);
            var jpegBytes = ms.ToArray();

            if (jpegBytes.Length == 0)
                return BadRequest("Empty Image");

            img.base64Image = Convert.ToBase64String(jpegBytes);

            if (Request.Headers.TryGetValue("X-Detections", out var detectionsHeader))
            {
                if (int.TryParse(detectionsHeader.FirstOrDefault(), out var detections))
                {
                    img.detections = detections;
                }
            }

            await _database.SaveChangesAsync();

            return Ok(new
            {
                message = "Image Updated",
                id = img.id,
                detections = img.detections
            });
        }

        #endregion

        #region GET Requests

        [Authorize]
        [HttpGet("getAll")]
        public async Task<IActionResult> getAll()
        {
            var userId = GetUserId();
            if (userId == null)
                return Unauthorized();

            var allImage = await _database.images
                .Where(i => i.userId == userId)
                .OrderBy(t => t.timestamp)
                .ToListAsync();

            if (allImage == null)
                return NotFound();

            return Ok(allImage);
        }

        [Authorize]
        [HttpGet("ByPage/{deviceId}/{page}")]
        public async Task<IActionResult> getByPage(int page, int deviceId)
        {
            var userId = GetUserId();
            if (userId == null)
                return Unauthorized();

            var device = await _database.devices.FirstOrDefaultAsync(d => d.deviceId == deviceId && d.userId == userId);
            if (device == null)
                return NotFound();

            int pageSize = 10;

            var imageList = await _database.images
                .Where(i => i.deviceId == deviceId)
                .OrderByDescending(i => i.timestamp)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            if (imageList == null || imageList.Count == 0)
                return NotFound();

            return Ok(imageList);
        }


        [HttpGet("getAllPlain")]
        public async Task<IActionResult> getAllPlain()
        {
            if (Request.Headers["Authorization"].FirstOrDefault() != "AdenSecretPassword")
                return Unauthorized();

            var allPlainImages = await _database.plainImages
                .OrderBy(t => t.timestamp)
                .ToListAsync();

            return Ok(allPlainImages);
        }

        [HttpGet("detectForTool/{imageID:int}")]
        public async Task<IActionResult> DetectForTool([FromRoute] int imageID)
        {
            if (Request.Headers["Authorization"].FirstOrDefault() != "AdenSecretPassword")
                return Unauthorized();

            var pythonUrl = $"http://127.0.0.1:9100/detect-for-tool/{imageID}";
            var client = _httpClientFactory.CreateClient();

            HttpResponseMessage response;

            try
            {
                response = await client.GetAsync(pythonUrl);
            }
            catch (HttpRequestException ex)
            {
                return StatusCode(502, $"Python service unreachable: {ex.Message}");
            }

            var body = await response.Content.ReadAsStringAsync();

            return StatusCode((int)response.StatusCode, body);
        }

        [HttpGet("getPlainById/{id:int}")]
        public async Task<IActionResult> getPlainById(int id)
        {
            if (HttpContext.Connection.LocalIpAddress == null ||
                HttpContext.Connection.RemoteIpAddress == null ||
                !HttpContext.Connection.LocalIpAddress.Equals(HttpContext.Connection.RemoteIpAddress))
            {
                return Unauthorized();
            }

            var img = await _database.plainImages.FirstOrDefaultAsync(i => i.id == id);
            if (img == null)
                return NotFound("Image not found");

            return Ok(img);
        }

        [HttpDelete("plainImage/{id:int}")]
        public async Task<IActionResult> deletePlainImage(int id)
        {
            if (Request.Headers["Authorization"].FirstOrDefault() != "AdenSecretPassword")
                return Unauthorized();

            var plainImage = await _database.plainImages.FirstOrDefaultAsync(i => i.id == id);
            if (plainImage == null)
                return NotFound("Plain Image not found");

            _database.plainImages.Remove(plainImage);
            await _database.SaveChangesAsync();

            return Ok(new { message = "Plain Image Deleted", id = plainImage.id });
        }

        [HttpGet("getMostRecent")]
        public async Task<IActionResult> getMostRecent()
        {
            var userId = GetUserId();
            if (userId == null)
                return Unauthorized();

            var recentImage = await _database.images
                .Where(i => i.userId == userId)
                .OrderByDescending(t => t.timestamp)
                .FirstOrDefaultAsync();

            if (recentImage == null)
                return NotFound();

            return Ok(recentImage);
        }

        [HttpGet("mostRecent/{deviceId}")]
        public async Task<IActionResult> mostRecent(int deviceId)
        {
            var userId = GetUserId();
            if (userId == null)
                return Unauthorized();

            var ownerUserId = userId.Value;

            var device = await _database.devices.FirstOrDefaultAsync(d => d.deviceId == deviceId);
            if (device != null)
            {
                var hasAccess = device.userId == userId ||
                    await _database.deviceUsers.AnyAsync(du =>
                        du.deviceId == deviceId &&
                        du.userId == userId &&
                        du.type == DeviceUserType.Shared);

                if (!hasAccess)
                    return NotFound();

                ownerUserId = device.userId;
            }

            var recentImage = await _database.images
                .Where(i => i.userId == ownerUserId && i.deviceId == deviceId)
                .OrderByDescending(t => t.timestamp)
                .FirstOrDefaultAsync();

            if (recentImage == null)
                return NotFound();

            return Ok(recentImage);
        }

        [HttpGet("getById/{id:int}")]
        public async Task<IActionResult> getById(int id)
        {
            if (HttpContext.Connection.LocalIpAddress == null ||
                HttpContext.Connection.RemoteIpAddress == null ||
                !HttpContext.Connection.LocalIpAddress.Equals(HttpContext.Connection.RemoteIpAddress))
            {
                return Unauthorized();
            }

            var img = await _database.images.FirstOrDefaultAsync(i => i.id == id);
            if (img == null)
                return NotFound("Image not found");

            return Ok(img);
        }

        #endregion

        private async Task CallPythonDetectorAsync(int id)
        {
            var pythonUrl = "http://127.0.0.1:9100/detect-image/" + id;

            var client = _httpClientFactory.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Post, pythonUrl);

            var resp = await client.SendAsync(req);

            if (!resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync();
                Console.WriteLine($"Python detector failed for image {id}: {(int)resp.StatusCode} {body}");
            }
        }
    }
}
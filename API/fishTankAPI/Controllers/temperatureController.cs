using Microsoft.AspNetCore.Mvc;
using FISHTANKAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using FISHTANKAPI.Helper;
using FISHTANKAPI.Enums;

namespace FISHTANKAPI.Controllers
{
    [ApiController]
    [Route("api/temperature")]
    public class TemperatureController : ApiControllerHelper
    {
        private readonly AppDbContext _database;

        public TemperatureController(AppDbContext database)
        {
            _database = database;
        }
        #region POST Requests
        //Shouldn't Use
        // [Authorize]
        // [HttpPost]
        // public async Task<IActionResult> Post([FromBody] double tempValue)
        // {
        //     var tokenTypeClaim = User.FindFirst("tokenType")?.Value;
        //     if(tokenTypeClaim == null || tokenTypeClaim != "device")
        //         return Unauthorized();

        //     var userIdClaim = User.FindFirst("userId")?.Value;
        //     if(userIdClaim == null)
        //         return Unauthorized();

        //     int userId = int.Parse(userIdClaim);

        //     var temperature = new Temperature
        //     {
        //         value = tempValue,
        //         timestamp = DateTime.UtcNow,
        //         userId = userId
        //     };

        //     Console.WriteLine("Temperature Received:" + temperature.value);

        //     _database.temperatures.Add(temperature);
        //     await _database.SaveChangesAsync();

        //     return Ok("Temperature received");
        //}
        #endregion
        #region GET Requests
        [Authorize]
        [HttpGet("getAll")]
        public async Task<IActionResult> getAll()
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var allTemps = await _database.temperatures.Where(t => t.userId == userId).OrderBy(t => t.timestamp).ToListAsync();
            if(allTemps == null)
                return NotFound();

            return Ok(allTemps);
        }

        [Authorize]
        [HttpGet("getMostRecent")]
        public async Task<IActionResult> getMostRecent()
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var recentTemp = await _database.temperatures.Where(t => t.userId == userId).OrderByDescending(t => t.timestamp).FirstOrDefaultAsync();
            
            if(recentTemp == null)
                return NotFound();

            return Ok(recentTemp);
        }

        [Authorize]
        [HttpGet("getLastHours/{hours}")]
        public async Task<IActionResult> getLastHours(int hours)
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var cutoff = DateTime.UtcNow.AddHours(-hours);

            var lastHourTemp = await _database.temperatures.Where(t => t.timestamp >= cutoff && t.userId == userId).OrderBy(t => t.timestamp).ToListAsync();
            if(lastHourTemp == null)
                return NotFound();

            return Ok(lastHourTemp);
        }

        [Authorize]
        [HttpGet("mostRecent/{deviceId}")]
        public async Task<IActionResult> mostRecent(int deviceId)
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var ownerUserId = userId.Value;
            var device = await _database.devices.FirstOrDefaultAsync(d => d.deviceId == deviceId);
            if (device != null)
            {
                var hasAccess = device.userId == userId || await _database.deviceUsers.AnyAsync(du =>
                    du.deviceId == deviceId &&
                    du.userId == userId &&
                    du.type == DeviceUserType.Shared);
                if (!hasAccess)
                    return NotFound();

                ownerUserId = device.userId;
            }

            var recentTemp = await _database.temperatures.Where(t => t.userId == ownerUserId && t.deviceId == deviceId).OrderByDescending(t => t.timestamp).FirstOrDefaultAsync();
            if(recentTemp == null)
                return NotFound();
            
            return Ok(recentTemp);
        }
        #endregion
    }
}

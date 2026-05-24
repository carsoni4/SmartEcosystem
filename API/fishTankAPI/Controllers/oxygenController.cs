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
    [Route("api/oxygen")]
    public class oxygenController : ApiControllerHelper
    {
        private readonly AppDbContext _database;

        public oxygenController(AppDbContext database)
        {
            _database = database;
        }
        #region POST Requests
        //Shouldn't use
        // [Authorize]
        // [HttpPost]
        // public async Task<IActionResult> Post([FromBody] double oxygenValue)
        // {
        //     var tokenTypeClaim = User.FindFirst("tokenType")?.Value;
        //     if(tokenTypeClaim == null || tokenTypeClaim != "device")
        //         return Unauthorized();

        //     var userIdClaim = User.FindFirst("userId")?.Value;
        //     if(userIdClaim == null)
        //         return Unauthorized();

        //     int userId = int.Parse(userIdClaim);

        //     var oxygen = new Oxygen
        //     {
        //         value = oxygenValue,
        //         timestamp = DateTime.UtcNow,
        //         userId = userId
        //     };

        //     Console.WriteLine("Oxygen Received:" + oxygen.value);

        //     _database.oxygens.Add(oxygen);
        //     await _database.SaveChangesAsync();

        //     return Ok("Oxygen received");
        // }
        #endregion
        #region GET Requests
        [Authorize]
        [HttpGet("getMostRecent")]
        public async Task<IActionResult> getMostRecent()
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var recentOxygen = await _database.oxygens.Where(t => t.userId == userId).OrderByDescending(t => t.timestamp).FirstOrDefaultAsync();
            if(recentOxygen == null)
                return NotFound();

            return Ok(recentOxygen);
        }

        [Authorize]
        [HttpGet("getAll")]
        public async Task<IActionResult> getAll()
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var allOxygen = await _database.oxygens.Where(t => t.userId == userId).OrderBy(t => t.timestamp).ToListAsync();
            if(allOxygen == null)
                return NotFound();

            return Ok(allOxygen);
        }

        [Authorize]
        [HttpGet("getLastHours/{hours}")]
        public async Task<IActionResult> getLastHours(int hours)
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            //How far back in hours it will look
            var cutoff = DateTime.UtcNow.AddHours(-hours);

            var lastHourOxygen = await _database.oxygens.Where(t => t.timestamp >= cutoff && t.userId == userId).OrderBy(t => t.timestamp).ToListAsync();
            if(lastHourOxygen == null)
                return NotFound();

            return Ok(lastHourOxygen);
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
            
            var recentOxygen = await _database.oxygens.Where(o => o.userId == ownerUserId && o.deviceId == deviceId).OrderByDescending(o => o.timestamp).FirstOrDefaultAsync();
            if(recentOxygen == null)
                return NotFound();

            return Ok(recentOxygen);
        }
        #endregion
    }
}

using Microsoft.AspNetCore.Mvc;
using FISHTANKAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using FISHTANKAPI.Helper;
using FISHTANKAPI.Enums;

namespace FISHTANKAPI.Controllers
{
    [ApiController]
    [Route("api/ph")]
    public class phController : ApiControllerHelper
    {
        private readonly AppDbContext _database;

        public phController(AppDbContext database)
        {
            _database = database;
        }
        #region POST Requests
        //Shouldn't be using this
        // [Authorize]
        // [HttpPost]
        // public async Task<IActionResult> Post([FromBody] double phValue)
        // {
        //     var tokenTypeClaim = User.FindFirst("tokenType")?.Value;
        //     if(tokenTypeClaim == null || tokenTypeClaim != "device")
        //         return Unauthorized();

        //     var userIdClaim = User.FindFirst("userId")?.Value;
        //     if(userIdClaim == null)
        //         return Unauthorized();

        //     int userId = int.Parse(userIdClaim);

        //     var ph = new PH
        //     {
        //         value = phValue,
        //         timestamp = DateTime.UtcNow,
        //         userId = userId
        //     };

        //     Console.WriteLine("PH Received:" + ph.value);

        //     _database.pHs.Add(ph);
        //     await _database.SaveChangesAsync();

        //     return Ok("PH received");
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

            var recentPH = await _database.pHs.Where(t => t.userId == userId).OrderByDescending(t => t.timestamp).FirstOrDefaultAsync();
            if(recentPH == null)
                return NotFound();

            return Ok(recentPH);
        }

        [Authorize]
        [HttpGet("getAll")]
        public async Task<IActionResult> getAll()
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var allPH = await _database.pHs.Where(t => t.userId == userId).OrderBy(t => t.timestamp).ToListAsync();
            if(allPH == null)
                return NotFound();

            return Ok(allPH);
        }

        [Authorize]
        [HttpGet("getLastHours/{hours}")]
        public async Task<IActionResult> getLastHours(int hours)
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var cutoff = DateTime.UtcNow.AddHours(-hours);

            var lastHourPHs = await _database.pHs.Where(t => t.timestamp >= cutoff && t.userId == userId).OrderBy(t => t.timestamp).ToListAsync();
            if(lastHourPHs == null)
                return NotFound();

            return Ok(lastHourPHs);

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

            var recentPH = await _database.pHs.Where(p => p.userId == ownerUserId && p.deviceId == deviceId).OrderByDescending(p => p.timestamp).FirstOrDefaultAsync();
            if(recentPH == null)
                return NotFound();
            
            return Ok(recentPH);
        }
        #endregion

    }
}

using Microsoft.AspNetCore.Mvc;
using FISHTANKAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using FISHTANKAPI.Helper;
using FISHTANKAPI.Enums;

namespace FISHTANKAPI.Controllers
{
    [ApiController]
    [Route("api/turb")]
    public class TurbController : ApiControllerHelper
    {
        private readonly AppDbContext _database;

        public TurbController(AppDbContext database)
        {
            _database = database;
        }
        #region POST Requests
        // POST REQUESTS ARE HANDLED IN postController as they are always sent as one
        // [Authorize]
        // [HttpPost]
        // public async Task<IActionResult> Post([FromBody] double turbValue)
        // {
        //     var tokenTypeClaim = User.FindFirst("tokenType")?.Value;
        //     if(tokenTypeClaim == null || tokenTypeClaim != "device")
        //         return Unauthorized();

        //     var userIdClaim = User.FindFirst("userId")?.Value;
        //     if(userIdClaim == null)
        //         return Unauthorized();

        //     int userId = int.Parse(userIdClaim);

        //     var turb = new Turb
        //     {
        //         value = turbValue,
        //         timestamp = DateTime.UtcNow,
        //         userId = userId
        //     };

        //     Console.WriteLine("Turb Received:" + turb.value);

        //     _database.turbs.Add(turb);
        //     await _database.SaveChangesAsync();

        //     return Ok("Turb received");
        // }
        
        #endregion
        #region GET Requests
        [Authorize]
        [HttpGet("getAll")]
        public async Task<IActionResult> getAll()
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var allTurbs = await _database.turbs.Where(t => t.userId == userId).OrderBy(t => t.timestamp).ToListAsync();
            if(allTurbs == null)
                return NotFound();

            return Ok(allTurbs);
        }

        [Authorize]
        [HttpGet("getMostRecent")]
        public async Task<IActionResult> getMostRecent()
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var recentTurb = await _database.turbs.Where(t => t.userId == userId).OrderByDescending(t => t.timestamp).FirstOrDefaultAsync();
            if(recentTurb == null)
                return NotFound();
            
            return Ok(recentTurb);
        }

        [Authorize]
        [HttpGet("getLastHours/{hours}")]
        public async Task<IActionResult> getLastHours(int hours)
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            var cutoff = DateTime.UtcNow.AddHours(-hours);

            var lastHourOxygen = await _database.turbs.Where(t => t.timestamp >= cutoff && t.userId == userId).OrderBy(t => t.timestamp).ToListAsync();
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

            var recentTurb = await _database.turbs.Where(t => t.userId == ownerUserId && t.deviceId == deviceId).OrderByDescending(t => t.timestamp).FirstOrDefaultAsync();
            if(recentTurb == null)
                return NotFound();
            
            return Ok(recentTurb);
        }
        #endregion
    }
}   

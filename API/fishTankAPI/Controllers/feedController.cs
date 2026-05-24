using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using FISHTANKAPI.models;
using FISHTANKAPI.Data;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Helper;

namespace FISHTANKAPI.Controllers
{
    [ApiController]
    [Route("api/feed")]
    public class feedController : ApiControllerHelper
    {
        private readonly AppDbContext _database;

        public feedController(AppDbContext database)
        {
            _database = database;
        }

        [Authorize]
        [HttpPut]
        public async Task<IActionResult> updateFeed([FromBody] Feed feedToUpdate)
        {
            var userId = GetUserId();
            if (userId == null)
                return Unauthorized();

            var device = await _database.devices.FirstOrDefaultAsync(d => d.userId == userId && d.deviceId == feedToUpdate.deviceId);
            if (device == null)
                return Forbid();

            var feed = await _database.feeds.FirstOrDefaultAsync(f => f.deviceId == device.deviceId);

            if (feed == null)
            {
                feed = new Feed
                {
                    deviceId = device.deviceId,
                    interval = feedToUpdate.interval,
                    rotations = feedToUpdate.rotations + 1
                };

                _database.feeds.Add(feed);
            }
            else
            {
                feed.interval = feedToUpdate.interval;
                feed.rotations = feedToUpdate.rotations;
            }

            await _database.SaveChangesAsync();

            return Ok(feed);
        }

        [Authorize]
        [HttpGet("user/{deviceId}")]
        public async Task<IActionResult> getFeedForUser(int deviceId)
        {
            var userId = GetUserId();
            if (userId == null)
                return Unauthorized();

            var device = await _database.devices.FirstOrDefaultAsync(d => d.deviceId == deviceId && d.userId == userId);
            if (device == null)
                return NotFound();

            var feed = await _database.feeds.FirstOrDefaultAsync(f => f.deviceId == deviceId);
            if (feed == null)
            {
                feed = new Feed
                {
                    deviceId = deviceId,
                    interval = 0,
                    rotations = 0
                };

                _database.feeds.Add(feed);
                await _database.SaveChangesAsync();
            }

            return Ok(feed);
        }

        [Authorize]
        [HttpGet("get/{rotation}/{interval}")]
        public async Task<IActionResult> getFeedInfo(int rotation, int interval)
        {
            var deviceId = GetDeviceId();
            if (deviceId == null)
                return Unauthorized();

            var feed = await _database.feeds.FirstOrDefaultAsync(f => f.deviceId == deviceId);
            if (feed == null)
                return NotFound();

            if (feed.interval == -1)
                feed.interval = interval;

            if (feed.rotations == -1)
                feed.rotations = rotation;

            await _database.SaveChangesAsync();

            return Ok(feed);
        }
    }
}
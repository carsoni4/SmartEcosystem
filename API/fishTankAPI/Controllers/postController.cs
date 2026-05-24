using Microsoft.AspNetCore.Mvc;
using FISHTANKAPI.models;
using FISHTANKAPI.Data;
using FISHTANKAPI.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using FISHTANKAPI.Helper;
using FISHTANKAPI.Enums;

namespace FISHTANKAPI.Controllers
{
    [ApiController]
    [Route("api/post")]
    public class postController : ApiControllerHelper
    {

        private readonly AppDbContext _database;

        public postController(AppDbContext database)
        {
            _database = database;
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> Post([FromBody] postDTO reading)
        {
            DateTime unifiedTimestamp = DateTime.UtcNow;

            var userId = GetDeviceUserId();
            if(userId == null)
                return Unauthorized();

            var deviceId = GetDeviceId();
            if(deviceId == null)
                return Unauthorized();

            var ph = new PH
            {
                value = Math.Round(reading.phValue + 7.83, 2),
                timestamp = unifiedTimestamp,
                userId = userId.Value,
                deviceId = deviceId.Value
            };
            var turb = new Turb
            {
                value = reading.turbValue,
                timestamp = unifiedTimestamp,
                userId = userId.Value,
                deviceId = deviceId.Value
            };
            var oxygen = new Oxygen
            {
                value = Math.Round(reading.oxygenValue - 6.7, 2),
                timestamp = unifiedTimestamp,
                userId = userId.Value,
                deviceId = deviceId.Value
            };
            var temp = new Temperature
            {
                value = reading.tempValue,
                timestamp = unifiedTimestamp,
                userId = userId.Value,
                deviceId = deviceId.Value
            };

            _database.pHs.Add(ph);
            _database.turbs.Add(turb);
            _database.oxygens.Add(oxygen);
            _database.temperatures.Add(temp);
            await _database.SaveChangesAsync();

            return Ok("Values received");
        }

        [Authorize]
        [HttpGet("getLastReadings/{count}")]
        public async Task<IActionResult> GetLastHours(int count)
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            // Round function (minute precision)
            static DateTime RoundToMinute(DateTime dt)
            {
                return new DateTime(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, 0, DateTimeKind.Utc);
            }

            // Load all sensor data within cutoff
            var phData = await _database.pHs
                .Where(x => x.userId == userId)
                .OrderByDescending(x => x.timestamp)
                .ToListAsync();

            var turbData = await _database.turbs
                .Where(x => x.userId == userId)
                .OrderByDescending(x => x.timestamp)
                .ToListAsync();

            var oxyData = await _database.oxygens
                .Where(x => x.userId == userId)
                .OrderByDescending(x => x.timestamp)
                .ToListAsync();

            var tempData = await _database.temperatures
                .Where(x => x.userId == userId)
                .OrderByDescending(x => x.timestamp)
                .ToListAsync();

            // Group each dataset by rounded timestamp
            var phGrouped = phData
                .GroupBy(x => RoundToMinute(x.timestamp))
                .ToDictionary(g => g.Key, g => g.First().value);

            var turbGrouped = turbData
                .GroupBy(x => RoundToMinute(x.timestamp))
                .ToDictionary(g => g.Key, g => g.First().value);

            var oxyGrouped = oxyData
                .GroupBy(x => RoundToMinute(x.timestamp))
                .ToDictionary(g => g.Key, g => g.First().value);

            var tempGrouped = tempData
                .GroupBy(x => RoundToMinute(x.timestamp))
                .ToDictionary(g => g.Key, g => g.First().value);

            // Get all timestamps across all sensors
            var allTimestamps = phGrouped.Keys
                .Union(turbGrouped.Keys)
                .Union(oxyGrouped.Keys)
                .Union(tempGrouped.Keys)
                .OrderByDescending(t => t)
                .Take(count)
                .OrderBy(t => t)
                .ToList();

            // Build final combined data objects
            var result = allTimestamps.Select(ts => new
            {
                timestamp = ts,
                phValue = phGrouped.ContainsKey(ts) ? phGrouped[ts] : (double?)null,
                turbValue = turbGrouped.ContainsKey(ts) ? turbGrouped[ts] : (double?)null,
                oxygenValue = oxyGrouped.ContainsKey(ts) ? oxyGrouped[ts] : (double?)null,
                tempValue = tempGrouped.ContainsKey(ts) ? tempGrouped[ts] : (double?)null
            });

            return Ok(result);
        }

        [Authorize]
        [HttpGet("LastReadings/{deviceId}/{count}")]
        public async Task<IActionResult> lastReadings(int deviceId, int count)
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

            // Round function (minute precision)
            static DateTime RoundToMinute(DateTime dt)
            {
                return new DateTime(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, 0, DateTimeKind.Utc);
            }

            // Load all sensor data within cutoff and from given device
            var phData = await _database.pHs
                .Where(x => x.userId == ownerUserId && x.deviceId == deviceId)
                .OrderByDescending(x => x.timestamp)
                .ToListAsync();

            var turbData = await _database.turbs
                .Where(x => x.userId == ownerUserId && x.deviceId == deviceId)
                .OrderByDescending(x => x.timestamp)
                .ToListAsync();

            var oxyData = await _database.oxygens
                .Where(x => x.userId == ownerUserId && x.deviceId == deviceId)
                .OrderByDescending(x => x.timestamp)
                .ToListAsync();

            var tempData = await _database.temperatures
                .Where(x => x.userId == ownerUserId && x.deviceId == deviceId)
                .OrderByDescending(x => x.timestamp)
                .ToListAsync();

            // Group each dataset by rounded timestamp
            var phGrouped = phData
                .GroupBy(x => RoundToMinute(x.timestamp))
                .ToDictionary(g => g.Key, g => g.First().value);

            var turbGrouped = turbData
                .GroupBy(x => RoundToMinute(x.timestamp))
                .ToDictionary(g => g.Key, g => g.First().value);

            var oxyGrouped = oxyData
                .GroupBy(x => RoundToMinute(x.timestamp))
                .ToDictionary(g => g.Key, g => g.First().value);

            var tempGrouped = tempData
                .GroupBy(x => RoundToMinute(x.timestamp))
                .ToDictionary(g => g.Key, g => g.First().value);

            // Get all timestamps across all sensors
            var allTimestamps = phGrouped.Keys
                .Union(turbGrouped.Keys)
                .Union(oxyGrouped.Keys)
                .Union(tempGrouped.Keys)
                .OrderByDescending(t => t)
                .Take(count)
                .OrderBy(t => t)
                .ToList();

            // Build final combined data objects
            var result = allTimestamps.Select(ts => new
            {
                timestamp = ts,
                phValue = phGrouped.ContainsKey(ts) ? phGrouped[ts] : (double?)null,
                turbValue = turbGrouped.ContainsKey(ts) ? turbGrouped[ts] : (double?)null,
                oxygenValue = oxyGrouped.ContainsKey(ts) ? oxyGrouped[ts] : (double?)null,
                tempValue = tempGrouped.ContainsKey(ts) ? tempGrouped[ts] : (double?)null
            });

            if(result == null)
                return NotFound();

            return Ok(result);
        }

    }
}

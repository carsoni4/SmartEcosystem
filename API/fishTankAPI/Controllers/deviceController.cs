using Microsoft.AspNetCore.Mvc;
using FISHTANKAPI.Services;
using Microsoft.AspNetCore.Authorization;
using FISHTANKAPI.models;
using FISHTANKAPI.Data;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Helper;
using FISHTANKAPI.Enums;

namespace FISHTANKAPI.Controllers;

[ApiController]
[Route("api/device")]
public class DeviceController : ApiControllerHelper
{

    private readonly DevicePairingService _pairingService;
    private readonly AppDbContext _database;
    private readonly JwtTokenService _jwtService;
    private readonly emailService _emailService;

    public DeviceController(DevicePairingService pairingService, AppDbContext database, JwtTokenService jwtService, emailService emailService)
    {
        _pairingService = pairingService;
        _database = database;
        _jwtService = jwtService;
        _emailService = emailService;
    }

    /// <summary>
    /// Genrate a pairing code for a new device. The code is valid for 10 minutes and can only be used once. 
    /// The user must provide the device name in the request body. The user must be authenticated with a user token to access this endpoint.
    /// </summary>
    /// <param name="deviceName"></param>
    /// <returns>Returns a pairing code and the number of minutes until it expires</returns>
    [Authorize]
    [HttpPost("pair")]
    public IActionResult generatePairingCode([FromBody] string deviceName)
    {
        var userId = GetUserId();
        if(userId == null)
            return Unauthorized();

        string code = _pairingService.GeneratePairingCode(userId.Value, deviceName);

        return Ok(new {code, expiresInMinutes = 10});
    }

    /// <summary>
    /// Registers a new device using a pairing code. The device will be associated with the user who generated the pairing code. 
    /// The device will receive a JWT token that can be used to authenticate future requests. The pairing code is valid for 10 minutes and can only be used once. 
    /// After successful registration, the device information is stored in the database with an active status.
    /// </summary>
    /// <param name="code"></param>
    /// <returns>JWT Token For Device</returns>
    [HttpPost("register")]
    public async Task<IActionResult> registerDevice([FromBody] string code)
    {
        //Need to make sure that device tokens cant do injections or something here
        var payload = _pairingService.RedeemCode(code.Trim().ToUpper());
        if(payload == null)
            return BadRequest("Invalid pairing code.");
        
        string jti = Guid.NewGuid().ToString();

        Device device = new Device
        {
            userId = payload.UserId,
            deviceName = payload.DeviceName,
            tokenId = jti,
            isActive = true,
            createdAt = DateTime.UtcNow
        };

        _database.devices.Add(device);
        await _database.SaveChangesAsync();

        
        Feed feed = new Feed
        {
          interval = -1,
          rotations = -1,
          deviceId = device.deviceId,
        };
        
        _database.feeds.Add(feed);
        await _database.SaveChangesAsync();

        string token = _jwtService.GenerateDeviceToken(device.deviceId, device.userId, jti);
        return Ok(new { token });
    }

    /// <summary>
    /// Deactivates a device. The device will no longer be able to authenticate with its token. 
    /// The user must be authenticated with a user token to access this endpoint.
    /// </summary>
    /// <param name="deviceId"></param>
    /// <returns>Ok status if deactivated</returns>
    [Authorize]
    [HttpDelete("{deviceId}")]
    public async Task<IActionResult> deactivateDevice(int deviceId)
    {
        var userId = GetUserId();
        if(userId == null)
            return Unauthorized();

        var device = await _database.devices.FirstOrDefaultAsync(d => d.deviceId == deviceId && d.userId == userId);
        if (device == null)
            return NotFound(new {message = "Device not found."});

        device.isActive = false;

        var sharedUsers = new List<DeviceUser>();
        sharedUsers = await _database.deviceUsers.Where(d => d.deviceId == deviceId).ToListAsync();
        
        _database.deviceUsers.RemoveRange(sharedUsers);

        await _database.SaveChangesAsync();

        return Ok("Device deactivated.");
    }

    [Authorize]
    [HttpPut("{deviceId}/name")]
    public async Task<IActionResult> updateDeviceName(int deviceId, [FromBody] string newDeviceName)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if(userIdClaim == null)
            return Unauthorized();

        var tokenTypeClaim = User.FindFirst("tokenType")?.Value;
        if(tokenTypeClaim == null || tokenTypeClaim != "user")
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(newDeviceName))
            return BadRequest("Device name cannot be empty.");

        int userId = int.Parse(userIdClaim);

        var device = await _database.devices.FirstOrDefaultAsync(d => d.deviceId == deviceId && d.userId == userId);
        if (device == null)
            return NotFound("Device not found.");

        device.deviceName = newDeviceName.Trim();
        await _database.SaveChangesAsync();

        return Ok(new { device.deviceId, device.deviceName, device.isActive });
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> getDevices()
    {
        var tokenTypeClaim = User.FindFirst("tokenType")?.Value;
        if(tokenTypeClaim == null || tokenTypeClaim != "user")
            return Unauthorized();

        var userIdClaim = User.FindFirst("userId")?.Value;
        if(userIdClaim == null)
            return Unauthorized();
        
        int userId = int.Parse(userIdClaim);

        var devices = await _database.devices.Where(d => d.userId == userId).Select(d => new {
            d.deviceId,
            d.deviceName,
            d.isActive,
            d.createdAt
        }).ToListAsync();
        return Ok(devices);
    }

    //Called when accepting share request
    [Authorize]
    [HttpPost("share/{deviceId}")]
    public async Task<IActionResult> sharedDevices(int deviceId)
    {
        var userId = GetUserId();
        if(userId == null)
            return Unauthorized();

        var deviceUser = await _database.deviceUsers.FirstOrDefaultAsync(d => d.deviceId == deviceId && d.userId == userId && d.type == DeviceUserType.Pending);
        if(deviceUser == null)
            return NotFound();
        
        deviceUser.type = DeviceUserType.Shared;

        await _database.SaveChangesAsync();

        return Ok();
    }

    [Authorize]
    [HttpDelete("decline/{deviceId}")]
    public async Task<IActionResult> declineShare(int deviceId)
    {
        var userId = GetUserId();
        if(userId == null)
            return Unauthorized();
        
        var invite = await _database.deviceUsers.FirstOrDefaultAsync(d => d.userId == userId && d.deviceId == deviceId && d.type != DeviceUserType.Owner);
        if(invite == null)
            return NotFound();
        
        _database.Remove(invite);
        await _database.SaveChangesAsync();

        return Ok();
    }

    [Authorize]
    [HttpPost("share/{deviceId}/{email}")]
    public async Task<IActionResult> shareDevice(int deviceId, string email)
    {
        var ownerUserId = GetUserId();
        if(ownerUserId == null)
            return Unauthorized();

        //User Owns Device They Are Sharing
        Device? deviceBeingShared = await _database.devices.FirstOrDefaultAsync(d => d.deviceId == deviceId && d.userId == ownerUserId);
        if(deviceBeingShared == null)
            return NotFound();
        
        Login? ownerLogin = await _database.logins.FirstOrDefaultAsync(u => u.userId == ownerUserId);
        if(ownerLogin == null)
            return NotFound();

        //User thats being shared to
        var userBeingSharedTo = await _database.logins.FirstOrDefaultAsync(u => u.email.Equals(email.ToLower()));
        if(userBeingSharedTo == null)
            return NotFound(new {message = "User Not Found With That Email"});

        var existing = await _database.deviceUsers.FirstOrDefaultAsync(d => d.deviceId == deviceId && d.userId == userBeingSharedTo.userId);
        if(existing != null)
            return Conflict(new {message = "Already Shared"});

        if(ownerUserId == userBeingSharedTo.userId)
            return Conflict(new {message = "Cannot share tank to yourself"});

        //TODO: Remove and add to device creation
        //If there is not a Device User for the Owner create one for them
        //Ideally this should just be added when creating a new device but this is kinda retroactive
        //Sorry :) - Carson
        var ownerDeviceUser = await _database.deviceUsers.FirstOrDefaultAsync(d => d.userId == ownerUserId && d.deviceId == deviceId);
        if(ownerDeviceUser == null)
        {
            DeviceUser insertOwnerDeviceUser = new DeviceUser
            {
                deviceId = deviceBeingShared.deviceId,
                userId = ownerUserId.Value,
                type = DeviceUserType.Owner
            };
            await _database.deviceUsers.AddAsync(insertOwnerDeviceUser);
        }

        //Now create for person being shared to
        DeviceUser sharedDeviceUser = new DeviceUser
        {
            deviceId = deviceBeingShared.deviceId,
            userId = userBeingSharedTo.userId,
            type = DeviceUserType.Pending
        };

        await _database.deviceUsers.AddAsync(sharedDeviceUser);
        await _database.SaveChangesAsync();

        //TODO: Send websocket notification
        await _emailService.SendEmailAsync(userBeingSharedTo.email, $"Approve Fishtank: {deviceBeingShared.deviceName} Being Shared", $"Please look in shared tanks to accept or deny the tank: {deviceBeingShared.deviceName}");

        return Ok();
    }

    // Hello! I added a few extra endpoints that I needed. - Griff
    // Retrieves all pending tank invites for the logged-in user.
    // Returns a list of devices that have been shared with the user but not yet accepted.
    [Authorize]
    [HttpGet("share/pending")]
    public async Task<IActionResult> getPendingInvites()
    {
        var userId = GetUserId();
        if(userId == null)
            return Unauthorized();

        var pendingInvites = await _database.deviceUsers
            .Where(du => du.userId == userId && du.type == DeviceUserType.Pending)
            .Join(_database.devices, du => du.deviceId, d => d.deviceId, (du, d) => new { du, d })
            .Join(_database.logins, x => x.d.userId, l => l.userId, (x, l) => new {
                deviceId = x.d.deviceId,
                deviceName = x.d.deviceName,
                ownerName = l.username,
                ownerEmail = l.email,
                createdAt = x.d.createdAt
            })
            .ToListAsync();

        return Ok(pendingInvites);
    }

    // Retrieves all users a device is shared with (Owner access only).
    // Returns a list of all DeviceUser records for the specified device.
    [Authorize]
    [HttpGet("share/{deviceId}/users")]
    public async Task<IActionResult> getDeviceUsers(int deviceId)
    {
        var userId = GetUserId();
        if(userId == null)
            return Unauthorized();

        // Verify user owns this device
        var ownerRecord = await _database.deviceUsers
            .FirstOrDefaultAsync(du => du.deviceId == deviceId && du.userId == userId && du.type == DeviceUserType.Owner);
        
        if(ownerRecord == null)
            return Forbid();

        // Get all users with access to this device
        var deviceUsers = await _database.deviceUsers
            .Where(du => du.deviceId == deviceId)
            .Join(_database.logins, du => du.userId, l => l.userId, (du, l) => new {
                userId = du.userId,
                username = l.username,
                email = l.email,
                type = du.type.ToString()
            })
            .ToListAsync();

        return Ok(deviceUsers);
    }

    // Revokes access to a device for a user, Owners only
    // Removes the DeviceUser record, preventing the user from viewing the shared tank.
    [Authorize]
    [HttpDelete("share/{deviceId}/{userId}")]
    public async Task<IActionResult> revokeDeviceAccess(int deviceId, int userId)
    {
        var ownerId = GetUserId();
        if(ownerId == null)
            return Unauthorized();

        // Verify user owns this device
        var ownerRecord = await _database.deviceUsers
            .FirstOrDefaultAsync(du => du.deviceId == deviceId && du.userId == ownerId && du.type == DeviceUserType.Owner);
        
        if(ownerRecord == null)
            return Forbid();

        // Cannot revoke your own access
        if(ownerId == userId)
            return BadRequest(new { message = "Cannot revoke your own access." });

        // Find and remove the device user record
        var deviceUser = await _database.deviceUsers
            .FirstOrDefaultAsync(du => du.deviceId == deviceId && du.userId == userId);
        
        if(deviceUser == null)
            return NotFound(new { message = "User does not have access to this device." });

        _database.deviceUsers.Remove(deviceUser);
        await _database.SaveChangesAsync();

        return Ok(new { message = "User access revoked." });
    }

    // Gets a list of all devices shared with the user
    [Authorize]
    [HttpGet("shares")]
    public async Task<IActionResult> getSharedDevices()
    {
        var userId = GetUserId();
        if(userId == null)
            return Unauthorized();

        var sharedDevices = await _database.deviceUsers
            .Where(du => du.userId == userId && du.type == DeviceUserType.Shared)
            .Join(
                _database.devices,
                du => du.deviceId,
                device => device.deviceId,
                (du, device) => new
                {
                    device.deviceId,
                    device.deviceName,
                    device.isActive,
                    device.createdAt
                }
            )
            .ToListAsync();

        return Ok(sharedDevices);
    }
}

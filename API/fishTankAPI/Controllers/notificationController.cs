using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FISHTANKAPI.Helper;
using FISHTANKAPI.models;
using FISHTANKAPI.Data;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Services;
using System.Reflection.Metadata.Ecma335;
using Org.BouncyCastle.Asn1.Iana;
using fishTankAPI.Migrations;

namespace FISHTANKAPI.Controllers
{

    [ApiController]
    [Route("api/notification")]
    public class NotifyController : ApiControllerHelper
    {

        private readonly AppDbContext _database;
        private readonly emailService _emailService;
        public NotifyController(AppDbContext database, emailService emailService)
        {
            _database = database;
            _emailService = emailService;
        }
        
        private async Task<IActionResult> SendNotification(Func<Device, Notification> notificationFactory)
        {
            var deviceId = GetDeviceId();
            if (deviceId == null) 
                return Unauthorized();

            var userId = GetDeviceUserId();
            if (userId == null) 
                return Unauthorized();

            var stringUserId = userId.ToString();
            if (stringUserId == null) 
                return BadRequest();

            var device = await _database.devices.FirstOrDefaultAsync(d => d.deviceId == deviceId && d.userId == userId);
            if (device == null) 
                return NotFound();

            var notification = notificationFactory(device);
            await NotificationWebSocket.SendMessage(stringUserId, notification.toJson());
            try
            {
                var user = await _database.logins.FirstOrDefaultAsync(u => u.userId == userId);
                if(user == null)
                    return NotFound();
                var email = user.email;
                if(!String.IsNullOrEmpty(email))
                {     
                    var subject = $"Fishtank Alert From {device.deviceName}";
                    var body = notification.Message;
                    await _emailService.SendEmailAsync(user.email, subject, body);
                }    
            }
            catch(Exception ex)
            {
                Console.WriteLine("Failed To Send Email: " + ex.Message + " " + ex.StackTrace);
            }

            return Ok();
        }

        [Authorize]
        [HttpPost("FILTER")]
        public Task<IActionResult> FilterNotify([FromBody] double? reading) => SendNotification(device => new filterNotification(device.deviceName));

        [Authorize]
        [HttpPost("PH")]
        public Task<IActionResult> PHNotify([FromBody] double? reading) => SendNotification(device => new phNotification(device.deviceName, reading));

        [Authorize]
        [HttpPost("TURB")]
        public Task<IActionResult> TURBNotify([FromBody] double? reading) => SendNotification(device => new turbNotification(device.deviceName, reading));

        [Authorize]
        [HttpPost("OXYGEN")]
        public Task<IActionResult> OXYGENNotify([FromBody] double? reading) => SendNotification(device => new oxygenNotification(device.deviceName, reading));

        [Authorize]
        [HttpPost("TEMP")]
        public Task<IActionResult> TEMPNotify([FromBody] double? reading) => SendNotification(device => new temperatureNotification(device.deviceName, reading));

        [Authorize]
        [HttpPost("SDCARD")]
        public Task<IActionResult> SDCARDNotify() => SendNotification(device => new sdcardNotification(device.deviceName));

        //Send Test Notification
        [Authorize]
        [HttpPost("test")]
        public async Task<IActionResult> testNotification()
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            //This should create a toast notification on the frontend saying: Working
            await NotificationWebSocket.SendMessage(userId.Value.ToString(), "hello");
            return Ok("TEST NOTIF SENT");
        }
    }
}

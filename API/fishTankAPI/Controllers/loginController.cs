
using Microsoft.AspNetCore.Mvc;
using FISHTANKAPI.models;
using FISHTANKAPI.Data;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Services;
using Microsoft.AspNetCore.Identity;
using System.Threading.Tasks;
using FISHTANKAPI.DTO;
using FISHTANKAPI.Enums;
using System.IdentityModel.Tokens.Jwt;
using System.ComponentModel.DataAnnotations;
using FISHTANKAPI.Helper;
using Microsoft.AspNetCore.Authorization;

namespace FISHTANKAPI.Controllers
{
    [Route("api/auth")]
    [ApiController]
    public class loginController : ApiControllerHelper 
    {
        private readonly JwtTokenService _jwt;
        private readonly AppDbContext _database;
        private readonly PasswordHasher<Login> _passwordHasher;
        public loginController(JwtTokenService jwt, AppDbContext database, PasswordHasher<Login> passwordHasher)
        {
            _database = database;
            _jwt = jwt;
            _passwordHasher = passwordHasher;
        }

        [HttpGet("{userId}")]
        public async Task<IActionResult> userInfo(int userId)
        {
            var tokenUserId = GetUserId();
            if(tokenUserId == null)
                return Unauthorized();
            if(tokenUserId != userId)
                return Unauthorized();
            
            Login? user = await _database.logins.FirstOrDefaultAsync(u => u.userId == tokenUserId);
            if(user == null)
                return NotFound();
            
            userInfoDTO output = new userInfoDTO
            {
              username = user.username,
              email = user.email,
              userPicture = user.userPicture ?? "NOPICTURE" //No Picture if null
            };
            return Ok(output);
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDTO unsecureLogin)
        {
            Console.WriteLine("Trying Login");
            if(unsecureLogin == null || string.IsNullOrWhiteSpace(unsecureLogin.username) || String.IsNullOrWhiteSpace(unsecureLogin.password))
            {
                Console.WriteLine("Something Wrong With Login Checks");
                return Unauthorized("Invalid Login");
            }
            
            Login? user = await _database.logins.FirstOrDefaultAsync(u => u.username == unsecureLogin.username);
            
            if(user == null)
            {
                Console.WriteLine("Something Wrong With user var");
                return Unauthorized("Invalid Login");
            }
                
            PasswordVerificationResult result = _passwordHasher.VerifyHashedPassword(user, user.passwordHash, unsecureLogin.password);

            if(result == PasswordVerificationResult.Failed)
            {
                Console.WriteLine("Password Wrong?");
                return Unauthorized("Invalid Login");
            }

            Console.WriteLine("Should Work");   
            String token = _jwt.GenerateToken(user.userId, user.username);

            return Ok(new {token});
        }

        [HttpPost("createLogin")]
        public async Task<IActionResult> createLogin([FromBody] LoginDTO unsecureLogin)
        {
            String? imageError = null;
            if(unsecureLogin.email == null)
                return BadRequest("No Email Provided");
            var normalizedEmail = unsecureLogin.email.Trim().ToLower();
            var normalizedUsername = unsecureLogin.username.Trim();

            if(await _database.logins.AnyAsync(u => u.username == normalizedUsername))
                return BadRequest(new {message = "Username Taken"});
            if(await _database.logins.AnyAsync(u => u.email == normalizedEmail))
                return BadRequest("Email Taken");
            if(!new EmailAddressAttribute().IsValid(normalizedEmail))
                return BadRequest(new {message = "Non Valid Email"});
            if(unsecureLogin.userPicture != null && !ImageHelper.TryValidateBase64Image(unsecureLogin.userPicture, out imageError))
                return BadRequest(new {message = "Invalid Image: " + imageError});


            try
            {
                Login user = new Login
                {
                    username = normalizedUsername,
                    passwordHash = _passwordHasher.HashPassword(null!, unsecureLogin.password),
                    loginType = LoginType.User,
                    email = normalizedEmail,
                    userPicture = unsecureLogin.userPicture
                };
                
                _database.logins.Add(user);
                await _database.SaveChangesAsync();

                return Ok(new { user.username });
            }
            catch
            {
                return BadRequest(new {message = "Account Creation Failed"});
            }
        }

        [Authorize]
        [HttpPut("password")]
        public async Task<IActionResult> changePassword([FromBody] passwordChangeDTO unsecurePasswords)
        {
            if(unsecurePasswords == null || string.IsNullOrWhiteSpace(unsecurePasswords.newPassword) || string.IsNullOrWhiteSpace(unsecurePasswords.oldPassword))
                return BadRequest(new {message = "Invalid passwords"});

            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();
            
            Login? user = await _database.logins.FirstOrDefaultAsync(u => u.userId == userId);
            if(user == null)
                return NotFound();
            
            PasswordVerificationResult result = _passwordHasher.VerifyHashedPassword(user, user.passwordHash, unsecurePasswords.oldPassword);
            if(result == PasswordVerificationResult.Failed)
                return Unauthorized(new {message = "Incorrect Password"});
            
            //Should be good to swap passwords now
            user.passwordHash = _passwordHasher.HashPassword(null!, unsecurePasswords.newPassword);
            await _database.SaveChangesAsync();

            return Ok(new {message = "Password Succesfully Updated"});
        }

        [Authorize]
        [HttpPut]
        public async Task<IActionResult> updateLogin([FromBody] LoginDTO unsecureLogin)
        {
            var userId = GetUserId();
            if(userId == null)
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(unsecureLogin.username) || string.IsNullOrWhiteSpace(unsecureLogin.email))
                return BadRequest("Username and Email cannot be empty");

            var normalizedEmail = unsecureLogin.email.Trim().ToLower();
            if(!new EmailAddressAttribute().IsValid(normalizedEmail))
                return BadRequest("Non Valid Email");

            String? imageError = null;
            if(unsecureLogin.userPicture != null && !ImageHelper.TryValidateBase64Image(unsecureLogin.userPicture, out imageError))
                return BadRequest("Invalid Image: " + imageError);
            
            var normalizedUsername = unsecureLogin.username.Trim();
            if(await _database.logins.AnyAsync(u => u.username == normalizedUsername && u.userId != userId))
                return BadRequest("Username Taken");
            
            if(await _database.logins.AnyAsync(u => u.email == normalizedEmail && u.userId != userId))
                return BadRequest("Email Taken");
            
            Login? currentUser = await _database.logins.FirstOrDefaultAsync(u => u.userId == userId);
            if(currentUser == null)
                return NotFound("User Not Found");
            
            currentUser.email = normalizedEmail;
            currentUser.userPicture = unsecureLogin.userPicture;
            currentUser.username = normalizedUsername;
            await _database.SaveChangesAsync();

            return Ok("User Updated");
        }
    }
}

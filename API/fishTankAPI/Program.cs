using FISHTANKAPI.models;
using Microsoft.EntityFrameworkCore;
using FISHTANKAPI.Data;
using FISHTANKAPI.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);
var jwtSettings = builder.Configuration.GetSection("JWT"); //Pulling From appsettings.json
String jwtKey = jwtSettings["Key"] ?? throw new InvalidOperationException("JWT key is missing from appsettings.config");
byte[] key = Encoding.UTF8.GetBytes(jwtKey); 

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5000); //Public Traffic
    options.ListenLocalhost(5001); //Python Communication
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
          ValidateIssuer = true,
          ValidateAudience = true,
          ValidateLifetime = true,
          ValidateIssuerSigningKey = true,
          ValidIssuer = jwtSettings["Issuer"],
          ValidAudience = jwtSettings["Audience"],
          IssuerSigningKey = new SymmetricSecurityKey(key),
          ClockSkew = TimeSpan.Zero //Look into this  
        };
    }
);
builder.Services.AddMemoryCache();
builder.Services.AddScoped<DevicePairingService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<PasswordHasher<Login>>();
builder.Services.AddScoped<emailService>();
builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policy =>
        { //TODO: This allows traffic from anywhere, can probably restrict this a little at some point
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        });
});

//Registering Controllers
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString;
});

builder.Services.AddHttpClient();

//TODO: Change this to a env variable
//WILL NEED TO CHANGE THIS TO JUST A FILE NAME IF TESTING LOCALLY, PLEASE DONT PUSH WITH THIS CHANGED :)
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite("Data Source=/home/opc/DB/fishTankAPI.db"));

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite());

var app = builder.Build();
var jwtService = app.Services.GetRequiredService<JwtTokenService>();
var wsHandler = new NotificationWebSocket(jwtService);
app.UseAuthentication();
app.UseAuthorization();

//This is to apply database changes on launch of the server. Do Not Remove
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        db.Database.Migrate();
    }
    catch (Exception ex)
    {
        Console.WriteLine("Migration failed: " + ex);
    }
}

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseCors("AllowAll");
app.UseWebSockets();
app.Map("/api/ws", wsHandler.HandleWebSocket);
app.MapControllers();
app.Run();

public partial class Program {}
using System.Net.WebSockets;
using System.Text;
using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using FISHTANKAPI.Services;
using System.Security.Claims;

public class NotificationWebSocket
{
    // Keep track of all connected clients (userid mapped to websocket)
    private static readonly ConcurrentDictionary<string, WebSocket> _connections = new();

    private readonly JwtTokenService _jwtService;

    public NotificationWebSocket(JwtTokenService jwtService)
    {
        _jwtService = jwtService;
    }

    public async Task HandleWebSocket(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsync("WebSocket request expected");
            return;
        }

        var token = context.Request.Query["token"].ToString();
        if(string.IsNullOrEmpty(token))
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsync("Missing Token");
            return;
        }

        if(!_jwtService.TryValidateToken(token, out ClaimsPrincipal? principal))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Access Denied"); //Invalid Token
            return;
        }

        var userId = principal?.FindFirst("userId")?.Value;
        if(string.IsNullOrEmpty(userId))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Token Malformed"); //No "userId" field in the token
            return;
        }

        var socket = await context.WebSockets.AcceptWebSocketAsync();
        _connections.TryAdd(userId, socket);
        Console.WriteLine($"Client connected: {userId}");

        var buffer = new byte[1024 * 4];

        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    _connections.TryRemove(userId, out _);
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed by client", CancellationToken.None);
                    Console.WriteLine($"Client disconnected: {userId}");
                }
                //TODO: add else if here to recieve messages if needed later
            }
        }
        catch
        {
            _connections.TryRemove(userId, out _);
        }
    }

    //Send a message to all connected clients
    public static async Task BroadcastMessageAsync(string message)
    {
        var bytes = Encoding.UTF8.GetBytes(message);

        foreach (var kvp in _connections)
        {
            var socket = kvp.Value;
            if (socket.State == WebSocketState.Open)
            {
                await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
            }
        }
    }

    //Send a message to a specific userId (Notifications, and to kill the timer on the device pairing page once it has been paired.)
    public static async Task SendMessage(string userId, string message)
    {
        if(_connections.TryGetValue(userId, out var socket) && socket.State == WebSocketState.Open)
        {
            var bytes = Encoding.UTF8.GetBytes(message);
            await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
        }
    }
}

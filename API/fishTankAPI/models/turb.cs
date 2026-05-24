namespace FISHTANKAPI.models;

public class Turb
{
    public int id { get; set; }
    public required double value { get; set; }
    public required DateTime timestamp { get; set; } = DateTime.UtcNow;
    public required int userId { get; set; }
    public required int deviceId { get; set; }
}
namespace FISHTANKAPI.models;

public class Image
{
    public int id { get; set; }
    public required String base64Image { get; set; } = string.Empty;
    public required DateTime timestamp { get; set; } = DateTime.UtcNow;
    public required int userId { get; set; }
    public required int deviceId { get; set; }
    public required int detections { get; set; }
}
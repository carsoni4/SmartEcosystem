namespace FISHTANKAPI.models;

public class Temperature
{
    public int id { get; set; } //For DB ID
    public required double value { get; set; } //Temperature in Fahrenheit (only thing that needs to be sent from arduino)
    public required DateTime timestamp { get; set; } = DateTime.UtcNow; //Also for future use, can fill this in server side instead of sending from arduino
    public required int userId { get; set; }
    public required int deviceId { get; set; }
}
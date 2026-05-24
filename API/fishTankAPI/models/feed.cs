using System.ComponentModel.DataAnnotations;

namespace FISHTANKAPI.models;

public class Feed
{
    [Key]
    public int id { get; set; }
    public required int interval { get; set; }
    public required int rotations { get; set; }
    public required int deviceId { get; set; }
}
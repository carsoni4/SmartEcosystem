using System.ComponentModel.DataAnnotations;
using FISHTANKAPI.Enums;

namespace FISHTANKAPI.models;

public class Device
{
    [Key]
    public int deviceId { get; set; }
    public required int userId { get; set; }
    public required string deviceName { get; set; } 
    public required string tokenId { get; set; }
    public required bool isActive { get; set; } = true;
    public required DateTime createdAt { get; set; } = DateTime.UtcNow;
}
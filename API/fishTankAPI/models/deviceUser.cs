using FISHTANKAPI.Enums;
using System.ComponentModel.DataAnnotations;

namespace FISHTANKAPI.models;

public class DeviceUser
{ 
    [Key]
    public int Id { get; set; }
    public required int deviceId { get; set; }
    public required int userId { get; set; }
    public required DeviceUserType type { get; set; }
}
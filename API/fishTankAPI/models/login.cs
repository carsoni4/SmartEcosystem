using System.ComponentModel.DataAnnotations;
using System.Xml;
using FISHTANKAPI.Enums;

namespace FISHTANKAPI.models;

public class Login
{ 
    [Key]
    public int userId { get; set; }
    public required String username { get; set; }
    public required String passwordHash { get; set; }
    public required LoginType loginType { get; set; }
    public required String email { get; set; }
    public String? userPicture { get; set; } //Should be base64
}
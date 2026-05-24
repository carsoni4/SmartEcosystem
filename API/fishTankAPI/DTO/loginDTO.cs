using System.Xml;

namespace FISHTANKAPI.DTO;

public class LoginDTO
{
    public required String username { get; set; }
    public required String password { get; set; }
    public String? email { get; set; }
    public String? userPicture { get; set; }
}
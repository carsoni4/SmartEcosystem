namespace FISHTANKAPI.DTO;

public class userInfoDTO
{
    public required String username { get; set; }
    public required String email { get; set; }
    public String? userPicture { get; set; }
}
namespace FISHTANKAPI.DTO;

public class passwordChangeDTO
{
    public required String oldPassword { get; set; }
    public required String newPassword { get; set; }
}
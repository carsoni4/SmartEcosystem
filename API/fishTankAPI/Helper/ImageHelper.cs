namespace FISHTANKAPI.Helper
{
    public class ImageHelper
    {
        public static bool TryValidateBase64Image(string? base64String, out string? error)
        {
            const int MaxFileSizeBytes = 50 * 1024 * 1024; //50 MB (This is Huge and can be reduced - Carson)
            error = null;

            if (string.IsNullOrWhiteSpace(base64String))
            {
                error = "Empty image";
                return false;
            }

            //Remove data URI prefix if present
            if (base64String.Contains(',')) base64String = base64String.Substring(base64String.IndexOf(',') + 1);

            byte[] imageBytes;
            try
            {
                imageBytes = Convert.FromBase64String(base64String);
            }
            catch
            {
                error = "Invalid Base64";
                return false;
            }

            if (imageBytes.Length > MaxFileSizeBytes)
            {
                error = "Image too large";
                return false;
            }

            //Check for common image types
            if (imageBytes.Length < 4)
            {
                error = "Invalid image";
                return false;
            }

            //PNG: 89 50 4E 47
            if (imageBytes[0] == 0x89 && imageBytes[1] == 0x50 && imageBytes[2] == 0x4E && imageBytes[3] == 0x47)
                return true;

            //JPEG: FF D8 FF
            if (imageBytes[0] == 0xFF && imageBytes[1] == 0xD8 && imageBytes[2] == 0xFF)
                return true;

            //GIF: 47 49 46 38 DONT ALLOW GIF :)
            if (imageBytes[0] == 0x47 && imageBytes[1] == 0x49 && imageBytes[2] == 0x46 && imageBytes[3] == 0x38)
            {
                error = "Unsupported image format";
                return false;   
            }

            error = "Unsupported image format";
            return false;
        }
    }    
}

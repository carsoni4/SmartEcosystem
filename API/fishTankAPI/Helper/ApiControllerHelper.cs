using Microsoft.AspNetCore.Mvc;

namespace FISHTANKAPI.Helper
{
    [ApiController]
    public class ApiControllerHelper : ControllerBase
    {
        //This is a class for helpers and reused code for all API controller's
        //If it is specific to a controller please keep it in that class and not here. Thanks :) - Carson
        protected int? GetUserId()
        {
            if(!IsUserToken())
                return null;

            var userIdClaim = User.FindFirst("userId")?.Value;
            if (userIdClaim == null)
                return null;

            return int.Parse(userIdClaim);
        }

        //Since GetUserId checks for UserToken which is helpful in most cases this is also needed for the post
        protected int? GetDeviceUserId()
        {
            if(!IsDeviceToken())
                return null;
            
            var userIdClaim = User.FindFirst("userId")?.Value;
            if(userIdClaim == null)
                return null;
            
            return int.Parse(userIdClaim);
        }

        protected int? GetDeviceId()
        {
            if(!IsDeviceToken())
            {
                
                Console.WriteLine("Not Device Token");
                return null;
            }
                
            var deviceIdClaim = User.FindFirst("deviceId")?.Value;
            if(deviceIdClaim == null)
            {
                Console.WriteLine("DeviceIDClaimMissing");
                return null;
            }
                
            return int.Parse(deviceIdClaim);
        }

        protected bool IsUserToken()
        {
            return User.FindFirst("tokenType")?.Value == "user";
        }

        protected bool IsDeviceToken()
        {
            return User.FindFirst("tokenType")?.Value == "device";
        }
    }
}

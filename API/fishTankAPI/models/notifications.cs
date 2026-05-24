
using System.Text.Json;

namespace FISHTANKAPI.models;

public abstract class Notification
{
    public abstract string Type { get; }
    public abstract string Message { get; }
    public string toJson()
    {
        return JsonSerializer.Serialize(this);
    }
}

public class filterNotification(string TankName) : Notification
{
    public override string Type => "FILTER";
    public override string Message => "Filter Is Ready To Be Changed For Tank " + TankName;
}

public class phNotification(string TankName, double? reading) : Notification
{
    public override string Type => "PH";
    public override string Message => reading == null ? "PH value is NULL for Tank " + TankName : "Irregular PH Reading: " + reading.ToString() + " For Tank " + TankName;
}

public class turbNotification(string TankName, double? reading) : Notification
{
    public override string Type => "TURB";
    public override string Message => reading == null ? "Turbidity value is NULL For Tank " + TankName : "Irregular Turbidity Reading: " + reading.ToString() + " For Tank " + TankName;
}

public class oxygenNotification(string TankName, double? reading) : Notification
{
    public override string Type => "OXYGEN";
    public override string Message => reading == null ? "Oxygen value is NULL For Tank " + TankName : "Irregular Oxygen Reading: " + reading.ToString() + " For Tank " + TankName;
}

public class temperatureNotification(string TankName, double? reading) : Notification
{
    public override string Type => "TEMP";
    public override string Message => reading == null ? "Temperature value is NULL For Tank " + TankName : "Irregular Temperature Reading: " + reading.ToString() + " For Tank " + TankName;
}

public class sdcardNotification(string TankName) : Notification
{
    public override string Type => "SDCARD";
    public override string Message => "Please check SD Card connection or insert working SD Card for tank: " + TankName + ". Please restart once fixed.";
}

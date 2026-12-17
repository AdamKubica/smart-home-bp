namespace esp32dashboard.Models;

public class UzolDto
{
    public string NodeId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public DateTime LastSeen { get; set; }
    public bool IsOnline { get; set; }
}

public class MeranieDto
{
    public string NodeId { get; set; } = "";
    public string SensorType { get; set; } = "";
    public double Value { get; set; }
    public DateTime Timestamp { get; set; }
}

public class PristupDto
{
    public string NodeId { get; set; } = "";
    public string Uid { get; set; } = "";
    public string? Owner { get; set; }
    public bool Granted { get; set; }
    public DateTime Timestamp { get; set; }
}

public static class Cas
{
    public static DateTime NaMiestny(DateTime utc)
    {
        return DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
    }

    public static string PredKolko(DateTime utc)
    {
        TimeSpan rozdiel = DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (rozdiel < TimeSpan.Zero)
        {
            rozdiel = TimeSpan.Zero;
        }

        if (rozdiel.TotalSeconds < 60)
        {
            return $"pred {(int)rozdiel.TotalSeconds} s";
        }

        if (rozdiel.TotalMinutes < 60)
        {
            return $"pred {(int)rozdiel.TotalMinutes} min";
        }

        return NaMiestny(utc).ToString("d. M. yyyy H:mm");
    }
}
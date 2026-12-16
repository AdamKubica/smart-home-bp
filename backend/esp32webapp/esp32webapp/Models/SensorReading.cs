using System.ComponentModel.DataAnnotations;

namespace esp32webapp.Models;

public class SensorReading
{
    public int Id { get; set; }

    [MaxLength(32)]
    public string NodeId { get; set; } = "";

    [MaxLength(32)]
    public string SensorType { get; set; } = "";

    public double Value { get; set; }
    public DateTime Timestamp { get; set; }
}
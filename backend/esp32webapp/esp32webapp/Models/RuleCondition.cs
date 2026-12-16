using System.ComponentModel.DataAnnotations;

namespace esp32webapp.Models;

// Jedna podmienka pravidla, napr. izba1 / svetlo < 50
public class RuleCondition
{
    public int Id { get; set; }
    public int RuleId { get; set; }

    [MaxLength(32)]
    public string NodeId { get; set; } = "";

    [MaxLength(32)]
    public string SensorType { get; set; } = "";

    // Jeden z operátorov: <, <=, >, >=, ==, !=
    [MaxLength(2)]
    public string Operator { get; set; } = "";

    public double Value { get; set; }
}
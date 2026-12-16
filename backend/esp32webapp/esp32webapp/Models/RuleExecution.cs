using System.ComponentModel.DataAnnotations;

namespace esp32webapp.Models;

// Záznam o spustení pravidla (kedy a akú akciu poslalo)
public class RuleExecution
{
    public int Id { get; set; }
    public int RuleId { get; set; }

    [MaxLength(100)]
    public string ActionTopic { get; set; } = "";

    [MaxLength(50)]
    public string ActionPayload { get; set; } = "";

    public DateTime Timestamp { get; set; }
}
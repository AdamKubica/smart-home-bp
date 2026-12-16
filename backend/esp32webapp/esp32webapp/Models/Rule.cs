using System.ComponentModel.DataAnnotations;

namespace esp32webapp.Models;

// Pravidlo automatizácie: keď platia všetky podmienky, akcia sa pošle cez MQTT
public class Rule
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = "";

    public bool IsActive { get; set; } = true;

    // Akcia, napr. téma "dom/izba1/svetlo/prikaz" a správa "ON"
    [MaxLength(100)]
    public string ActionTopic { get; set; } = "";

    [MaxLength(50)]
    public string ActionPayload { get; set; } = "";

    public List<RuleCondition> Conditions { get; set; } = new();
}
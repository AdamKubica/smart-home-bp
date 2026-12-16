using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using esp32webapp.Data;
using esp32webapp.Models;

namespace esp32webapp.Services;

// Vyhodnocuje pravidlá automatizácie pri každom novom meraní
public class RuleEngine
{
    // Posledná známa hodnota každého senzora, kľúč napr. "izba1/svetlo"
    private readonly ConcurrentDictionary<string, double> _values = new();

    // Či pravidlo pri poslednom vyhodnotení platilo.
    // Akcia sa pošle len vtedy, keď pravidlo začne platiť, nie pri každom meraní.
    private readonly ConcurrentDictionary<int, bool> _lastResult = new();

    private readonly ILogger<RuleEngine> _logger;

    public RuleEngine(ILogger<RuleEngine> logger)
    {
        _logger = logger;
    }

    // Uloží novú hodnotu senzora a vráti pravidlá, ktoré práve začali platiť
    public async Task<List<Rule>> EvaluateAsync(AppDbContext db, string nodeId, string sensorType, double value)
    {
        _values[Key(nodeId, sensorType)] = value;

        // Stačí vyhodnotiť aktívne pravidlá, ktoré sa tohto senzora týkajú
        var rules = await db.Rules
            .Include(r => r.Conditions)
            .Where(r => r.IsActive &&
                        r.Conditions.Any(c => c.NodeId == nodeId && c.SensorType == sensorType))
            .AsNoTracking()
            .ToListAsync();

        var triggered = new List<Rule>();

        foreach (var rule in rules)
        {
            bool platiTeraz = rule.Conditions.All(Plati);
            bool platiloPredtym = _lastResult.GetValueOrDefault(rule.Id);
            _lastResult[rule.Id] = platiTeraz;

            if (platiTeraz && !platiloPredtym)
            {
                _logger.LogInformation("Pravidlo '{Nazov}' začalo platiť", rule.Name);
                triggered.Add(rule);
            }
        }

        return triggered;
    }

    public void ResetRule(int ruleId)
    {
        _lastResult.TryRemove(ruleId, out _);
    }

    private bool Plati(RuleCondition c)
    {
        // Ak zo senzora ešte neprišla žiadna hodnota, podmienka neplatí
        if (!_values.TryGetValue(Key(c.NodeId, c.SensorType), out double v))
            return false;

        return c.Operator switch
        {
            "<" => v < c.Value,
            "<=" => v <= c.Value,
            ">" => v > c.Value,
            ">=" => v >= c.Value,
            "==" => v == c.Value,
            "!=" => v != c.Value,
            _ => false
        };
    }

    private static string Key(string nodeId, string sensorType) => $"{nodeId}/{sensorType}";
}
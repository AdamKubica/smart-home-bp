using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using esp32webapp.Data;
using esp32webapp.Models;
using esp32webapp.Services;

namespace esp32webapp.Controllers;

public record ConditionInput(string NodeId, string SensorType, string Operator, double Value);
public record RuleInput(string Name, bool IsActive, string ActionTopic, string ActionPayload, List<ConditionInput> Conditions);
public record RuleActiveInput(bool IsActive);

[ApiController]
[Route("api/[controller]")]
public class RulesController : ControllerBase
{
    private static readonly Regex NamePattern = new("^[A-Za-z0-9_-]{1,32}$");
    private static readonly Regex ActionTopicPattern = new("^dom/[A-Za-z0-9_-]{1,32}/[A-Za-z0-9_-]{1,32}/prikaz$");
    private static readonly Regex PayloadPattern = new("^[A-Za-z0-9_.-]{1,50}$");

    private static readonly string[] Operators = { "<", "<=", ">", ">=", "==", "!=" };

    private const int MaxConditions = 5;

    private readonly AppDbContext _db;
    private readonly RuleEngine _engine;

    public RulesController(AppDbContext db, RuleEngine engine)
    {
        _db = db;
        _engine = engine;
    }

    // GET api/rules
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Rule>>> GetAll()
    {
        var rules = await _db.Rules
            .Include(r => r.Conditions)
            .OrderBy(r => r.Name)
            .ToListAsync();

        return Ok(rules);
    }

    // GET api/rules/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Rule>> Get(int id)
    {
        var rule = await _db.Rules
            .Include(r => r.Conditions)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (rule == null)
        {
            return NotFound();
        }

        return Ok(rule);
    }

    // GET api/rules/executions?count=50
    // Posledné spustenia pravidiel aj s názvom pravidla.
    [HttpGet("executions")]
    public async Task<IActionResult> GetExecutions([FromQuery] int count = 50)
    {
        if (count < 1 || count > 500)
        {
            return BadRequest("Parameter count musí byť v rozsahu 1 až 500.");
        }

        var executions = await _db.RuleExecutions
            .OrderByDescending(e => e.Timestamp)
            .Take(count)
            .Select(e => new
            {
                e.Id,
                e.RuleId,
                RuleName = _db.Rules
                    .Where(r => r.Id == e.RuleId)
                    .Select(r => r.Name)
                    .FirstOrDefault(),
                e.ActionTopic,
                e.ActionPayload,
                e.Timestamp
            })
            .ToListAsync();

        return Ok(executions);
    }

    // POST api/rules
    [HttpPost]
    public async Task<ActionResult<Rule>> Create(RuleInput input)
    {
        string? error = Validate(input);
        if (error != null)
        {
            return BadRequest(error);
        }

        var rule = new Rule();
        Fill(rule, input);

        _db.Rules.Add(rule);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(Get), new { id = rule.Id }, rule);
    }

    // PUT api/rules/1
    // Nahradí celé pravidlo vrátane všetkých podmienok.
    [HttpPut("{id:int}")]
    public async Task<ActionResult<Rule>> Update(int id, RuleInput input)
    {
        string? error = Validate(input);
        if (error != null)
        {
            return BadRequest(error);
        }

        var rule = await _db.Rules
            .Include(r => r.Conditions)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (rule == null)
        {
            return NotFound();
        }

        rule.Conditions.Clear();
        Fill(rule, input);
        await _db.SaveChangesAsync();

        _engine.ResetRule(rule.Id);

        return Ok(rule);
    }

    // PATCH api/rules/1/active
    // Telo: { "isActive": false } -> pravidlo sa vypne bez zmazania
    [HttpPatch("{id:int}/active")]
    public async Task<ActionResult<Rule>> SetActive(int id, RuleActiveInput input)
    {
        var rule = await _db.Rules
            .Include(r => r.Conditions)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (rule == null)
        {
            return NotFound();
        }

        rule.IsActive = input.IsActive;
        await _db.SaveChangesAsync();

        _engine.ResetRule(rule.Id);

        return Ok(rule);
    }

    // DELETE api/rules/1
    // Spolu s pravidlom sa zmažú aj jeho podmienky a záznamy o spusteniach.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var rule = await _db.Rules.FindAsync(id);
        if (rule == null)
        {
            return NotFound();
        }

        _db.Rules.Remove(rule);
        await _db.SaveChangesAsync();

        _engine.ResetRule(id);

        return NoContent();
    }

    private static string? Validate(RuleInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 100)
        {
            return "Názov pravidla je povinný a môže mať najviac 100 znakov.";
        }

        if (!ActionTopicPattern.IsMatch(input.ActionTopic ?? ""))
        {
            return "Téma akcie musí mať tvar dom/<uzol>/<zariadenie>/prikaz, napríklad dom/izba1/svetlo/prikaz.";
        }

        if (!PayloadPattern.IsMatch(input.ActionPayload ?? ""))
        {
            return "Správa akcie môže obsahovať len písmená, čísla a znaky . _ - (napríklad ON alebo OFF).";
        }

        if (input.Conditions == null || input.Conditions.Count == 0)
        {
            return "Pravidlo musí mať aspoň jednu podmienku.";
        }

        if (input.Conditions.Count > MaxConditions)
        {
            return $"Pravidlo môže mať najviac {MaxConditions} podmienok.";
        }

        foreach (var c in input.Conditions)
        {
            if (!NamePattern.IsMatch(c.NodeId ?? "") || !NamePattern.IsMatch(c.SensorType ?? ""))
            {
                return "ID uzla a typ senzora môžu obsahovať len písmená, čísla, '-' a '_'.";
            }

            if (!Operators.Contains(c.Operator))
            {
                return "Neplatný operátor. Povolené sú: < <= > >= == !=";
            }

            if (double.IsNaN(c.Value) || double.IsInfinity(c.Value))
            {
                return "Hodnota podmienky musí byť číslo.";
            }
        }

        return null;
    }

    private static void Fill(Rule rule, RuleInput input)
    {
        rule.Name = input.Name.Trim();
        rule.IsActive = input.IsActive;
        rule.ActionTopic = input.ActionTopic;
        rule.ActionPayload = input.ActionPayload;

        foreach (var c in input.Conditions)
        {
            rule.Conditions.Add(new RuleCondition
            {
                NodeId = c.NodeId,
                SensorType = c.SensorType,
                Operator = c.Operator,
                Value = c.Value
            });
        }
    }
}
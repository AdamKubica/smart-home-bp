using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MQTTnet;
using MQTTnet.Client;
using esp32webapp.Data;
using esp32webapp.Models;

namespace esp32webapp.Services;

public class MqttListenerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMqttClient _client;
    private readonly ILogger<MqttListenerService> _logger;
    private readonly IConfiguration _config;
    private readonly RuleEngine _rules;

    public MqttListenerService(IServiceScopeFactory scopeFactory, ILogger<MqttListenerService> logger,
                               IConfiguration config, RuleEngine rules)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _config = config;
        _rules = rules;
        _client = new MqttFactory().CreateMqttClient();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Adresa brokera je v appsettings.json (sekcia Mqtt), aby sa dala zmeniť bez úpravy kódu
        string host = _config["Mqtt:Host"] ?? "localhost";
        int port = _config.GetValue("Mqtt:Port", 1883);
        string clientId = _config["Mqtt:ClientId"] ?? "dotnet-backend";

        string? username = _config["Mqtt:Username"];
        string? password = _config["Mqtt:Password"];

        var builder = new MqttClientOptionsBuilder()
            .WithTcpServer(host, port)
            .WithClientId(clientId);

        if (!string.IsNullOrEmpty(username))
        {
            builder = builder.WithCredentials(username, password);
        }

        var options = builder.Build();

        _client.ApplicationMessageReceivedAsync += HandleMessageAsync;

        // Ak spojenie spadne alebo sa nepodarí, skúšame to znova každých 5 sekúnd
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!_client.IsConnected)
            {
                try
                {
                    await _client.ConnectAsync(options, stoppingToken);
                    _logger.LogInformation("MQTT pripojený k {Host}:{Port}", host, port);

                    await _client.SubscribeAsync("dom/#", cancellationToken: stoppingToken);
                    _logger.LogInformation("Odoberám tému dom/#");
                }
                catch (OperationCanceledException)
                {
                    break; // aplikácia sa vypína
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("Pripojenie k MQTT zlyhalo: {Sprava}. Skúsim znova o 5 s.", ex.Message);
                }
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
    private async Task HandleMessageAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        string topic = e.ApplicationMessage.Topic;
        string payload = Encoding.UTF8.GetString(e.ApplicationMessage.PayloadSegment);

        _logger.LogInformation("Prišlo [{Topic}]: {Payload}", topic, payload);

        // očakávame dom/{uzol}/{typ}; príkazy a odpovede (4 časti) ignorujeme
        var parts = topic.Split('/');
        if (parts.Length != 3 || parts[0] != "dom") return;

        string nodeId = parts[1];
        string type = parts[2];

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Každá správa od uzla aktualizuje jeho záznam v tabuľke Nodes
        await UpdateNodeAsync(db, nodeId, type, payload.Trim());

        // Správa o stave (online/offline) nie je meranie, ďalej ju nespracúvame
        if (type == "stav") return;

        if (type == "rfid")
        {
            await HandleRfidAsync(db, nodeId, payload.Trim());
            return;
        }

        if (!double.TryParse(payload, CultureInfo.InvariantCulture, out double value))
            return;

        db.SensorReadings.Add(new SensorReading
        {
            NodeId = nodeId,
            SensorType = type,
            Value = value,
            Timestamp = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        // Nové meranie môže spustiť pravidlá automatizácie
        var triggered = await _rules.EvaluateAsync(db, nodeId, type, value);

        foreach (var rule in triggered)
        {
            await PublishAsync(rule.ActionTopic, rule.ActionPayload);

            db.RuleExecutions.Add(new RuleExecution
            {
                RuleId = rule.Id,
                ActionTopic = rule.ActionTopic,
                ActionPayload = rule.ActionPayload,
                Timestamp = DateTime.UtcNow
            });
        }

        if (triggered.Count > 0)
        {
            await db.SaveChangesAsync();
        }
    }

    private async Task UpdateNodeAsync(AppDbContext db, string nodeId, string type, string payload)
    {
        var node = await db.Nodes.FirstOrDefaultAsync(n => n.NodeId == nodeId);

        // Neznámy uzol sa zaregistruje automaticky pri prvej správe
        if (node == null)
        {
            node = new Node { NodeId = nodeId, Name = nodeId };
            db.Nodes.Add(node);
            _logger.LogInformation("Nový uzol zaregistrovaný: {Node}", nodeId);
        }

        if (type == "stav")
        {
            // "offline" posiela broker sám, keď sa uzol neočakávane odpojí (Last Will)
            node.IsOnline = payload == "online";
        }
        else
        {
            node.IsOnline = true;
            node.LastSeen = DateTime.UtcNow;
            if (string.IsNullOrEmpty(node.Type))
                node.Type = UrciTypUzla(type);
        }

        await db.SaveChangesAsync();
    }

    // Typ uzla odvodíme od toho, aké dáta posiela
    private static string UrciTypUzla(string type) => type switch
    {
        "teplota" or "svetlo" => "prostredie",
        "rfid" => "rfid",
        "pohyb" => "pohyb",
        _ => ""
    };

    private async Task HandleRfidAsync(AppDbContext db, string nodeId, string uid)
    {
        var card = await db.RfidCards.FirstOrDefaultAsync(c => c.Uid == uid);
        bool granted = card != null && card.IsActive;

        db.AccessLogs.Add(new AccessLog
        {
            NodeId = nodeId,
            Uid = uid,
            Granted = granted,
            Timestamp = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var response = new MqttApplicationMessageBuilder()
            .WithTopic($"dom/{nodeId}/rfid/odpoved")
            .WithPayload(granted ? "OK" : "DENY")
            .Build();
        await _client.PublishAsync(response);

        _logger.LogInformation("RFID {Uid} na uzle {Node}: {Vysledok}",
            uid, nodeId, granted ? "POVOLENÉ" : "ZAMIETNUTÉ");
    }

    public async Task<bool> PublishAsync(string topic, string payload, CancellationToken ct = default)
    {
        if (!_client.IsConnected)
            return false;

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .Build();

        await _client.PublishAsync(message, ct);
        _logger.LogInformation("Odoslaný príkaz [{Topic}]: {Payload}", topic, payload);
        return true;
    }
}
using Microsoft.EntityFrameworkCore;
using esp32webapp.Models;

namespace esp32webapp.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<SensorReading> SensorReadings => Set<SensorReading>();
    public DbSet<Node> Nodes => Set<Node>();
    public DbSet<Rule> Rules => Set<Rule>();
    public DbSet<RfidCard> RfidCards => Set<RfidCard>();
    public DbSet<AccessLog> AccessLogs => Set<AccessLog>();
    public DbSet<RuleCondition> RuleConditions => Set<RuleCondition>();
    public DbSet<RuleExecution> RuleExecutions => Set<RuleExecution>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RfidCard>()
            .HasIndex(c => c.Uid)
            .IsUnique();

        modelBuilder.Entity<Node>()
            .HasIndex(n => n.NodeId)
            .IsUnique();

        modelBuilder.Entity<RfidCard>().HasData(
            new RfidCard { Id = 1, Uid = "A1B2C3D4", OwnerName = "Adam", IsActive = true },
            new RfidCard { Id = 2, Uid = "11223344", OwnerName = "Host", IsActive = true },
            new RfidCard { Id = 3, Uid = "DEADBEEF", OwnerName = "Stara karta", IsActive = false }
        );

        modelBuilder.Entity<SensorReading>()
            .HasIndex(r => new { r.NodeId, r.SensorType, r.Timestamp });

        modelBuilder.Entity<Rule>()
           .HasMany(r => r.Conditions)
           .WithOne()
           .HasForeignKey(c => c.RuleId)
           .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RuleExecution>()
            .HasOne<Rule>()
            .WithMany()
            .HasForeignKey(e => e.RuleId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RuleExecution>()
            .HasIndex(e => e.Timestamp);

        modelBuilder.Entity<Rule>().HasData(
            new Rule
            {
                Id = 1,
                Name = "Svetlo pri pohybe v tme",
                IsActive = true,
                ActionTopic = "dom/izba1/svetlo/prikaz",
                ActionPayload = "ON"
            },
            new Rule
            {
                Id = 2,
                Name = "Vypnutie svetla bez pohybu",
                IsActive = true,
                ActionTopic = "dom/izba1/svetlo/prikaz",
                ActionPayload = "OFF"
            }
        );

        modelBuilder.Entity<RuleCondition>().HasData(
            new RuleCondition { Id = 1, RuleId = 1, NodeId = "chodba", SensorType = "pohyb", Operator = "==", Value = 1 },
            new RuleCondition { Id = 2, RuleId = 1, NodeId = "izba1", SensorType = "svetlo", Operator = "<", Value = 100 },
            new RuleCondition { Id = 3, RuleId = 2, NodeId = "chodba", SensorType = "pohyb", Operator = "==", Value = 0 }
        );
    }
}
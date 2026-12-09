using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IndustrialWebWorkbench;

public sealed class IndustrialDbContext : DbContext
{
    private readonly string _connectionString;

    public IndustrialDbContext(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();
    }

    public DbSet<TelemetryRecordEntity> TelemetryRecords => Set<TelemetryRecordEntity>();
    public DbSet<WorkOrderEntity> WorkOrders => Set<WorkOrderEntity>();
    public DbSet<AlarmEventEntity> Alarms => Set<AlarmEventEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite(_connectionString);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TelemetryRecordEntity>(entity =>
        {
            entity.ToTable("TelemetryRecords");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).ValueGeneratedOnAdd();
            entity.Property(record => record.DeviceId).IsRequired().HasMaxLength(32);
        });

        modelBuilder.Entity<WorkOrderEntity>(entity =>
        {
            entity.ToTable("WorkOrders");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.DeviceId).IsRequired().HasMaxLength(32);
            entity.Property(order => order.Description).IsRequired().HasMaxLength(120);
        });

        modelBuilder.Entity<AlarmEventEntity>(entity =>
        {
            entity.ToTable("AlarmEvents");
            entity.HasKey(alarm => alarm.Id);
            entity.Property(alarm => alarm.DeviceId).IsRequired().HasMaxLength(32);
            entity.Property(alarm => alarm.Message).IsRequired().HasMaxLength(160);
            entity.Property(alarm => alarm.Status).IsRequired().HasMaxLength(32);
        });
    }
}

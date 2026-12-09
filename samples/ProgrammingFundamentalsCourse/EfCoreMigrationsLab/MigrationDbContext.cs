using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EfCoreMigrationsLab;

public sealed class MigrationDbContext : DbContext
{
    public MigrationDbContext(string databasePath)
    {
        DatabasePath = databasePath;
    }

    public string DatabasePath { get; }

    public DbSet<WorkOrderEntity> WorkOrders => Set<WorkOrderEntity>();

    public static string ConnectionStringFor(string databasePath) =>
        new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite(ConnectionStringFor(DatabasePath));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WorkOrderEntity>(entity =>
        {
            entity.ToTable("WorkOrders");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.DeviceId).IsRequired().HasMaxLength(32);
            entity.Property(order => order.Description).IsRequired().HasMaxLength(120);
            entity.Property(order => order.Priority).HasDefaultValue(0);
            entity.Property(order => order.RowVersion).IsConcurrencyToken().ValueGeneratedNever();
        });
    }
}

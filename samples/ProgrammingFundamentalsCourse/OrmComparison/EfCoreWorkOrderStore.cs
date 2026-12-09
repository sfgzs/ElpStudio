using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace OrmComparison;

public sealed class WorkOrderDbContext : DbContext
{
    private readonly string _connectionString;

    public WorkOrderDbContext(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString();
    }

    public DbSet<WorkOrderEntity> WorkOrders => Set<WorkOrderEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite(_connectionString);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WorkOrderEntity>(entity =>
        {
            entity.ToTable("WorkOrders");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Id).ValueGeneratedOnAdd();
            entity.Property(record => record.DeviceId).IsRequired().HasMaxLength(WorkOrderRules.MaxDeviceIdLength);
            entity.Property(record => record.Description).IsRequired().HasMaxLength(WorkOrderRules.MaxDescriptionLength);
            entity.Property(record => record.CreatedAtUtc).IsRequired();
        });
    }
}

/// <summary>EF Core 实现：Repository 中集中处理迁移、变更跟踪、事务与查询。</summary>
public sealed class EfCoreWorkOrderStore
{
    private readonly string _databasePath;

    public EfCoreWorkOrderStore(string databasePath) => _databasePath = databasePath;

    public void Initialize()
    {
        using var context = new WorkOrderDbContext(_databasePath);
        context.Database.EnsureCreated();
    }

    public void AddBatch(IEnumerable<WorkOrderDraft> drafts)
    {
        var items = new List<WorkOrderEntity>();
        foreach (WorkOrderDraft draft in drafts)
        {
            WorkOrderRules.EnsureValid(draft);
            items.Add(new WorkOrderEntity
            {
                DeviceId = draft.DeviceId,
                Description = draft.Description,
                CreatedAtUtc = draft.CreatedAtUtc
            });
        }

        using var context = new WorkOrderDbContext(_databasePath);
        using var transaction = context.Database.BeginTransaction();
        context.WorkOrders.AddRange(items);
        context.SaveChanges();
        transaction.Commit();
    }

    public IReadOnlyList<WorkOrderEntity> GetAll()
    {
        using var context = new WorkOrderDbContext(_databasePath);
        return context.WorkOrders.AsNoTracking().OrderBy(record => record.Id).ToList();
    }
}

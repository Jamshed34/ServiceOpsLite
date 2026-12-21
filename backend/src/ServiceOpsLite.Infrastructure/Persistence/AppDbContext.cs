using Microsoft.EntityFrameworkCore;

namespace ServiceOpsLite.Infrastructure.Persistence;

/// <summary>
/// Primary Entity Framework Core database context for ServiceOps Lite.
/// Business and tenant tables will be added in subsequent phases.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

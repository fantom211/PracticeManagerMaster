using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PracticeManager.Staff.Infrastructure.Data;

/// <summary>Design-time factory used only by EF Core migrations tooling.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=practice_manager_design;Username=postgres;Password=postgres")
            .Options;
        return new AppDbContext(options);
    }
}

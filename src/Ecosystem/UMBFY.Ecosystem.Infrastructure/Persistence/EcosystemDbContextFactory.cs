using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace UMBFY.Ecosystem.Infrastructure.Persistence;

public sealed class EcosystemDbContextFactory : IDesignTimeDbContextFactory<EcosystemDbContext>
{
    public EcosystemDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<EcosystemDbContext>()
            .UseSqlite("Data Source=umbfy-ecosystem.db")
            .Options;
        return new EcosystemDbContext(options);
    }
}

using Dordam.Application.Common.Interfaces.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Dordam.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools, so migrations can be created and applied without
/// booting the API host. Reads the connection string from the <c>DORDAM_DB</c> environment
/// variable, falling back to the local development database.
/// </summary>
public class DordamDbContextFactory : IDesignTimeDbContextFactory<DordamDbContext>
{
    private const string LocalDefault =
        "Host=localhost;Port=5432;Database=dordam_dev;Username=postgres;Password=postgres";

    public DordamDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("DORDAM_DB") ?? LocalDefault;

        var options = new DbContextOptionsBuilder<DordamDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new DordamDbContext(options, new DesignTimeTenantProvider());
    }

    /// <summary>Design time has no signed-in business; the tools only need the model shape.</summary>
    private sealed class DesignTimeTenantProvider : ITenantProvider
    {
        public Guid? BusinessId => null;
    }
}

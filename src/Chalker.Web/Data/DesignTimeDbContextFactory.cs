using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chalker.Web.Data;

/// <summary>Lets <c>dotnet ef migrations add</c> build the model without any configuration.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ChalkerDbContext>
{
    public ChalkerDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql("Host=localhost").Options);
}

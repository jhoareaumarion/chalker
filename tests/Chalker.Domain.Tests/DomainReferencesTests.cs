using System.Reflection;

namespace Chalker.Domain.Tests;

public class DomainReferencesTests
{
    // ADR 0001: Chalker.Domain has no dependency on ASP.NET Core, EF Core or Npgsql.
    [Fact]
    public void Domain_references_no_infrastructure()
    {
        var domain = Assembly.Load("Chalker.Domain");

        var references = domain.GetReferencedAssemblies().Select(a => a.Name ?? "").ToList();

        Assert.DoesNotContain(references, name =>
            name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
            || name.StartsWith("Npgsql", StringComparison.Ordinal));
    }
}

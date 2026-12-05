using System.Text;
using Chalker.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Data;

internal sealed class ChalkerDbContext(DbContextOptions<ChalkerDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<Athlete> Athletes => Set<Athlete>();

    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Athlete>(athlete =>
        {
            athlete.ToTable("athletes");
            athlete.Property(a => a.Id).ValueGeneratedNever();
            athlete.Property(a => a.DisplayName).HasMaxLength(Athlete.DisplayNameMaxLength);
            athlete.HasIndex(a => new { a.Issuer, a.Subject }).IsUnique();
        });

        modelBuilder.Entity<AuthSession>(session =>
        {
            session.ToTable("auth_sessions");
            session.HasOne<Athlete>().WithMany().HasForeignKey(s => s.AthleteId).OnDelete(DeleteBehavior.Cascade);
            session.HasIndex(s => s.ExpiresAt);
        });

        modelBuilder.Entity<DataProtectionKey>().ToTable("data_protection_keys");

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(SnakeCase(property.Name));
            }
        }
    }

    private static string SnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(name[i]));
        }

        return builder.ToString();
    }
}

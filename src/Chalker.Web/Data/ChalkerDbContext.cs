using System.Text;
using Chalker.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Data;

internal sealed class ChalkerDbContext(DbContextOptions<ChalkerDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<Athlete> Athletes => Set<Athlete>();

    public DbSet<Movement> Movements => Set<Movement>();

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

        modelBuilder.Entity<Movement>(movement =>
        {
            movement.ToTable("movements");
            movement.Property(m => m.Id).ValueGeneratedNever();
            movement.Property(m => m.Name).HasMaxLength(Movement.NameMaxLength);
            movement.Property(m => m.NameKey).HasMaxLength(Movement.NameMaxLength);
            movement.HasIndex(m => m.NameKey).IsUnique();
            movement.HasOne<Athlete>().WithMany().HasForeignKey(m => m.CreatedByAthleteId).OnDelete(DeleteBehavior.Restrict);
            movement.ToTable(t => t.HasCheckConstraint("ck_movements_name_length", "char_length(btrim(name)) between 2 and 60"));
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

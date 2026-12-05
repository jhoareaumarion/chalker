using System.Security.Cryptography;
using System.Text;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Auth;

/// <summary>
/// Server-side sessions (ADR 0004). The cookie carries a random key; the ticket is stored in
/// <c>auth_sessions</c> under the SHA-256 of that key, protected with the data-protection keys.
/// Deleting the row ends the session whatever copy of the cookie exists.
/// </summary>
internal sealed class DbTicketStore(IServiceScopeFactory scopes, IDataProtectionProvider dataProtection, TimeProvider time)
    : ITicketStore
{
    private readonly IDataProtector _protector = dataProtection.CreateProtector("Chalker.AuthSessions.v1");

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow();
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();

        // Expired rows are cleaned up at sign-in; no scheduled job is needed.
        await db.AuthSessions.Where(s => s.ExpiresAt <= now).ExecuteDeleteAsync();

        db.AuthSessions.Add(new AuthSession
        {
            Id = Hash(key),
            AthleteId = AthleteIdOf(ticket),
            Ticket = Protect(ticket),
            CreatedAt = now,
            ExpiresAt = ticket.Properties.ExpiresUtc ?? now,
        });
        await db.SaveChangesAsync();
        return key;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var id = Hash(key);
        var session = await db.AuthSessions.SingleOrDefaultAsync(s => s.Id == id);
        if (session is null)
        {
            return;
        }

        session.Ticket = Protect(ticket);
        session.AthleteId = AthleteIdOf(ticket);
        await db.SaveChangesAsync();
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var id = Hash(key);
        var now = time.GetUtcNow();
        var session = await db.AuthSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.ExpiresAt > now);
        return session is null ? null : Unprotect(session.Ticket);
    }

    public async Task RemoveAsync(string key)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var id = Hash(key);
        await db.AuthSessions.Where(s => s.Id == id).ExecuteDeleteAsync();
    }

    /// <summary>Reads a stored ticket back. Null when it cannot be decrypted.</summary>
    public AuthenticationTicket? Unprotect(byte[] stored)
    {
        try
        {
            return TicketSerializer.Default.Deserialize(_protector.Unprotect(stored));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private byte[] Protect(AuthenticationTicket ticket) => _protector.Protect(TicketSerializer.Default.Serialize(ticket));

    private static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    private static Guid? AthleteIdOf(AuthenticationTicket ticket) =>
        Guid.TryParse(ticket.Principal.FindFirst(ChalkerClaims.AthleteId)?.Value, out var id) ? id : null;
}

/// <summary>Points the cookie handler at <see cref="DbTicketStore"/>.</summary>
internal sealed class UseDbTicketStore(DbTicketStore store, TimeProvider time)
    : Microsoft.Extensions.Options.IConfigureNamedOptions<CookieAuthenticationOptions>
{
    public void Configure(string? name, CookieAuthenticationOptions options)
    {
        options.SessionStore = store;
        options.TimeProvider = time;
    }

    public void Configure(CookieAuthenticationOptions options) => Configure(null, options);
}

using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

internal enum WithingsStatus
{
    /// <summary>Never connected, refused, or disconnected on purpose: Profil offers « Connecter ».</summary>
    NotConnected,

    Connected,

    /// <summary>Revoked or expired in Open Wearables while Chalker still counts it as connected: the access was lost.</summary>
    Lost,

    /// <summary>Open Wearables did not answer: Profil keeps the last state Chalker knows, and says nothing wrong.</summary>
    Unknown,
}

/// <summary>The state Profil shows. <c>KnownConnected</c> is what Chalker remembers, used when Open Wearables does not answer.</summary>
internal sealed record WithingsState(WithingsStatus Status, DateTimeOffset? LastSyncedAt, bool KnownConnected)
{
    /// <summary>Connected for Open Wearables, or remembered as connected when it does not answer.</summary>
    public bool Connected => Status == WithingsStatus.Connected || (Status == WithingsStatus.Unknown && KnownConnected);
}

/// <summary>
/// The athlete's Withings connection (ADR 0058): its state, read from Open Wearables, and the Open Wearables user,
/// created on the first connection. Every method takes the signed-in athlete's row, never an identifier from a request.
/// </summary>
internal sealed class WithingsAccount(ChalkerDbContext db, OpenWearables wearables, TimeProvider time, ILogger<WithingsAccount> logger)
{
    public async Task<WithingsState> State(Athlete athlete, CancellationToken cancellationToken)
    {
        var known = athlete.WithingsConnectedAt is not null;
        if (athlete.WearablesUserId is not { } user)
        {
            return new(WithingsStatus.NotConnected, null, known);
        }

        var read = await wearables.Withings(user, cancellationToken);
        if (!read.Answered)
        {
            return new(WithingsStatus.Unknown, null, known);
        }

        if (read.Connection is { Active: true } active)
        {
            // First seen connected: a user the operator attached, connected from the portal.
            if (!known)
            {
                await db.Athletes.Where(a => a.Id == athlete.Id && a.WithingsConnectedAt == null)
                    .ExecuteUpdateAsync(set => set.SetProperty(a => a.WithingsConnectedAt, time.GetUtcNow()), cancellationToken);
            }

            return new(WithingsStatus.Connected, active.LastSyncedAt, true);
        }

        return read.Connection is not null && known
            ? new(WithingsStatus.Lost, read.Connection.LastSyncedAt, true)
            : new(WithingsStatus.NotConnected, null, known);
    }

    /// <summary>
    /// The athlete's Open Wearables user, created without name or email the first time. Creating is not idempotent, so
    /// the identifier is saved before anything else. Null when Open Wearables did not create it.
    /// </summary>
    public async Task<Guid?> User(Athlete athlete, CancellationToken cancellationToken)
    {
        if (athlete.WearablesUserId is { } existing)
        {
            return existing;
        }

        if (await wearables.CreateUser(cancellationToken) is not { } created)
        {
            return null;
        }

        var saved = await db.Athletes.Where(a => a.Id == athlete.Id && a.WearablesUserId == null)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.WearablesUserId, created), CancellationToken.None);
        if (saved == 1)
        {
            logger.LogInformation("Athlete {AthleteId} got a user in Open Wearables", athlete.Id);
            return created;
        }

        // Another request of the same athlete saved its user first: keep that one, delete this one.
        await wearables.DeleteUser(created, CancellationToken.None);
        return await db.Athletes.Where(a => a.Id == athlete.Id).Select(a => a.WearablesUserId).SingleAsync(cancellationToken);
    }
}

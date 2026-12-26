using System.Linq.Expressions;
using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

internal enum ConnectionStatus
{
    /// <summary>Never connected, refused, or disconnected on purpose: the catalogue offers « Connecter ».</summary>
    NotConnected,

    Connected,

    /// <summary>Revoked or expired in Open Wearables while Chalker still counts it as connected: the access was lost.</summary>
    Lost,

    /// <summary>Open Wearables did not answer: Profil keeps the last state Chalker knows, and says nothing wrong.</summary>
    Unknown,
}

/// <summary>The state Profil shows for an app. <c>KnownConnected</c> is what Chalker remembers, used when Open Wearables does not answer.</summary>
internal sealed record ConnectionState(WearableApp App, ConnectionStatus Status, DateTimeOffset? LastSyncedAt, bool KnownConnected, MissingAccess Missing = MissingAccess.None)
{
    /// <summary>Connected for Open Wearables, or remembered as connected when it does not answer.</summary>
    public bool Connected => Status == ConnectionStatus.Connected || (Status == ConnectionStatus.Unknown && KnownConnected);

    /// <summary>Profil lists it, and the catalogue shows it connected: a lost access counts.</summary>
    public bool Listed => Connected || Status == ConnectionStatus.Lost;
}

/// <summary>
/// The athlete's connections to the apps of Open Wearables (ADR 0058, #862): their state, read from Open Wearables in
/// one call, and the Open Wearables user, created on the first connection to any app and shared by all. Every method
/// takes the signed-in athlete's row, never an identifier from a request.
/// </summary>
internal sealed class WearablesAccount(ChalkerDbContext db, ChalkerSettings settings, OpenWearables wearables, TimeProvider time, ILogger<WearablesAccount> logger)
{
    /// <summary>The state of every app offered, in the order of <see cref="WearablesSettings.Apps"/>.</summary>
    public async Task<IReadOnlyList<ConnectionState>> States(Athlete athlete, CancellationToken cancellationToken)
    {
        var apps = settings.Wearables?.Apps ?? [];
        if (athlete.WearablesUserId is not { } user)
        {
            return [.. apps.Select(app => new ConnectionState(app, ConnectionStatus.NotConnected, null, app.ConnectedAtOf(athlete) is not null))];
        }

        var read = await wearables.Connections(user, cancellationToken);
        var states = new List<ConnectionState>();
        foreach (var app in apps)
        {
            states.Add(await State(athlete, app, read, cancellationToken));
        }

        return states;
    }

    private async Task<ConnectionState> State(Athlete athlete, WearableApp app, ConnectionsRead read, CancellationToken cancellationToken)
    {
        var known = app.ConnectedAtOf(athlete) is not null;
        if (!read.Answered)
        {
            return new(app, ConnectionStatus.Unknown, null, known);
        }

        var connection = read.Of(app);
        if (connection is { Active: true })
        {
            // First seen connected: a user the operator attached, connected from the portal.
            if (!known)
            {
                await db.Athletes.Where(a => a.Id == athlete.Id && a.SiteDeletedAt == null)
                    .Where(IsNull(app))
                    .ExecuteUpdateAsync(set => set.SetProperty(app.ConnectedAt, time.GetUtcNow()), cancellationToken);
            }

            return new(app, ConnectionStatus.Connected, connection.LastSyncedAt, true, app.MissingFrom(connection.Scope));
        }

        return connection is not null && known
            ? new(app, ConnectionStatus.Lost, connection.LastSyncedAt, true)
            : new(app, ConnectionStatus.NotConnected, null, known);
    }

    /// <summary><c>a => a.{column} == null</c>, for the app's column.</summary>
    private static Expression<Func<Athlete, bool>> IsNull(WearableApp app) =>
        Expression.Lambda<Func<Athlete, bool>>(
            Expression.Equal(app.ConnectedAt.Body, Expression.Constant(null, typeof(DateTimeOffset?))),
            app.ConnectedAt.Parameters);

    /// <summary>
    /// The athlete's Open Wearables user, created without name or email the first time, whichever app asks first.
    /// Creating is not idempotent, so the identifier is saved before anything else. Null when Open Wearables did not
    /// create it.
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

        var saved = await db.Athletes.Where(a => a.Id == athlete.Id && a.WearablesUserId == null && a.SiteDeletedAt == null)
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

namespace Chalker.Web.Data;

/// <summary>
/// A server-side sign-in session. The cookie holds only a random identifier; the row is keyed by its
/// SHA-256 hash. <see cref="AthleteId"/> is null for a signed-in user outside the Chalker group.
/// </summary>
internal sealed class AuthSession
{
    public required byte[] Id { get; init; }

    public Guid? AthleteId { get; set; }

    public required byte[] Ticket { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset ExpiresAt { get; set; }
}

namespace Chalker.Domain;

/// <summary>
/// A member of the Chalker group who has signed in at least once. Identified by the token's
/// issuer and subject only; email and username are never used to match an account.
/// </summary>
public sealed class Athlete
{
    public const int DisplayNameMaxLength = 200;

    private Athlete(Guid id, string issuer, string subject, string displayName, DateTimeOffset joinedAt)
    {
        Id = id;
        Issuer = issuer;
        Subject = subject;
        DisplayName = displayName;
        JoinedAt = joinedAt;
        LastSignInAt = joinedAt;
    }

    public Guid Id { get; private set; }

    public string Issuer { get; private set; }

    public string Subject { get; private set; }

    public string DisplayName { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public DateTimeOffset LastSignInAt { get; private set; }

    public static Athlete FirstSignIn(string issuer, string subject, string displayName, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuer);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        return new Athlete(Guid.CreateVersion7(now), issuer, subject, Truncate(displayName), now);
    }

    public void SignedInAgain(string displayName, DateTimeOffset now)
    {
        DisplayName = Truncate(displayName);
        LastSignInAt = now;
    }

    /// <summary>The <c>name</c> claim, falling back to <c>preferred_username</c>, then to the subject.</summary>
    public static string ChooseDisplayName(string? name, string? preferredUsername, string subject) =>
        !string.IsNullOrWhiteSpace(name) ? name.Trim()
        : !string.IsNullOrWhiteSpace(preferredUsername) ? preferredUsername.Trim()
        : subject;

    private static string Truncate(string displayName) =>
        displayName.Length <= DisplayNameMaxLength ? displayName : displayName[..DisplayNameMaxLength];
}

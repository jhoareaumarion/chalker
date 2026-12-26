namespace Chalker.Web.Auth;

/// <summary>The claims Chalker keeps in a session. Raw OIDC names, no inbound mapping.</summary>
internal static class ChalkerClaims
{
    public const string Subject = "sub";
    public const string Issuer = "iss";
    public const string Name = "name";
    public const string PreferredUsername = "preferred_username";

    // Kept in the session only, to sign bug reports (#180); never stored with the athlete.
    public const string GivenName = "given_name";
    public const string FamilyName = "family_name";
    public const string Email = "email";

    /// <summary>A member without an athlete yet: they arrived on Android, where the app comes first (#1139).</summary>
    public const string Newcomer = "chalker_newcomer";

    /// <summary>The internal athlete identifier. Present only for members of the Chalker group.</summary>
    public const string AthleteId = "chalker_athlete";
}

internal static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in athlete, or null for a user outside the Chalker group.</summary>
    public static Guid? AthleteId(this System.Security.Claims.ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst(ChalkerClaims.AthleteId)?.Value, out var id) ? id : null;
}

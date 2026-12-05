namespace Chalker.Web.Auth;

/// <summary>The claims Chalker keeps in a session. Raw OIDC names, no inbound mapping.</summary>
internal static class ChalkerClaims
{
    public const string Subject = "sub";
    public const string Issuer = "iss";
    public const string Name = "name";
    public const string PreferredUsername = "preferred_username";

    /// <summary>The internal athlete identifier. Present only for members of the Chalker group.</summary>
    public const string AthleteId = "chalker_athlete";
}

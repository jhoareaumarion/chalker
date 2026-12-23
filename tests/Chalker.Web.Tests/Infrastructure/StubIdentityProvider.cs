using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>A Keycloak user as the stub issues them.</summary>
public sealed record StubUser(string Subject, string? Name = "Enzo Muzart", string? PreferredUsername = "enzo", params string[] Groups)
{
    public string? GivenName { get; init; }

    public string? FamilyName { get; init; }

    public string? Email { get; init; }

    public static StubUser Member(string subject = "athlete-a", string? name = "Enzo Muzart") => new(subject, name, "enzo", "chalker");
}

/// <summary>Faults the stub can put into the tokens it issues.</summary>
/// <param name="NotSigned">The algorithm "none".</param>
/// <param name="SignedWithThePublicKey">HS256, the public key of the stub, which anyone can read, taken as the secret.</param>
public sealed record TokenFaults(string? Issuer = null, string? Audience = null, bool Expired = false, bool SignedByAnotherKey = false, bool NotSigned = false, bool SignedWithThePublicKey = false);

/// <summary>
/// An OpenID provider inside the test process (ADR 0010): discovery, keys, token and end-session
/// endpoints, served to the application's real OIDC handler through its back-channel.
/// The browser side (authorisation endpoint) is played by <see cref="SignInFlow"/>.
/// </summary>
public sealed class StubIdentityProvider : HttpMessageHandler
{
    public const string Issuer = "https://idp.test/realms/test";
    public const string ClientId = "chalker";

    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "stub-key" };
    private readonly RsaSecurityKey _otherKey = new(RSA.Create(2048)) { KeyId = "stub-key" };
    private readonly ConcurrentDictionary<string, (StubUser User, string Nonce, string Challenge, TokenFaults Faults)> _codes = new();

    /// <summary>When true, every back-channel request fails as if Keycloak were down.</summary>
    public bool Down { get; set; }

    /// <summary>The ID-token claim that carries the user's groups.</summary>
    public string GroupClaim { get; set; } = "groups";

    public static Uri AuthorizationEndpoint => new(Issuer + "/protocol/openid-connect/auth");

    public static Uri EndSessionEndpoint => new(Issuer + "/protocol/openid-connect/logout");

    public string IssueCode(StubUser user, string nonce, string codeChallenge, TokenFaults? faults = null)
    {
        var code = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
        _codes[code] = (user, nonce, codeChallenge, faults ?? new TokenFaults());
        return code;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Down)
        {
            throw new HttpRequestException("Connection refused (stub identity provider is down)");
        }

        var path = request.RequestUri!.AbsolutePath;
        return path switch
        {
            "/realms/test/.well-known/openid-configuration" => Json(Discovery()),
            "/realms/test/protocol/openid-connect/certs" => Json(new { keys = new[] { JsonWebKeyConverter.ConvertFromRSASecurityKey(PublicPart(_key)) } }),
            "/realms/test/protocol/openid-connect/token" => await Token(request, cancellationToken),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private static object Discovery() => new Dictionary<string, object>
    {
        ["issuer"] = Issuer,
        ["authorization_endpoint"] = AuthorizationEndpoint.ToString(),
        ["token_endpoint"] = Issuer + "/protocol/openid-connect/token",
        ["jwks_uri"] = Issuer + "/protocol/openid-connect/certs",
        ["end_session_endpoint"] = EndSessionEndpoint.ToString(),
        ["response_types_supported"] = new[] { "code" },
        ["subject_types_supported"] = new[] { "public" },
        ["id_token_signing_alg_values_supported"] = new[] { "RS256" },
        ["code_challenge_methods_supported"] = new[] { "S256" },
    };

    private async Task<HttpResponseMessage> Token(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));
        if (form["grant_type"] != "authorization_code" || !_codes.TryRemove(form["code"].ToString(), out var pending))
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = JsonContent.Create(new { error = "invalid_grant" }) };
        }

        // PKCE S256: the verifier must hash to the challenge sent with the authorisation request.
        var verifier = form["code_verifier"].ToString();
        var expected = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        if (verifier.Length == 0 || expected != pending.Challenge || form["client_secret"] != "client-secret")
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = JsonContent.Create(new { error = "invalid_grant" }) };
        }

        return Json(new
        {
            access_token = "stub-access-token-" + Guid.NewGuid(),
            refresh_token = "stub-refresh-token-" + Guid.NewGuid(),
            token_type = "Bearer",
            expires_in = 300,
            id_token = IdToken(pending.User, pending.Nonce, pending.Faults),
        });
    }

    /// <summary>The access token Keycloak gives the app (#1149): the audience of a mapper, and the organization.</summary>
    public string AccessToken(StubUser user, string audience, TokenFaults? faults = null, params (string Name, object Value)[] more)
    {
        var claims = new Dictionary<string, object> { ["sub"] = user.Subject, ["azp"] = "chalker-app", ["typ"] = "Bearer" };
        if (user.Groups.Length > 0)
        {
            claims[GroupClaim] = user.Groups;
        }

        foreach (var (name, value) in more)
        {
            claims[name] = value;
        }

        return Sign(claims, audience, faults ?? new TokenFaults());
    }

    private string IdToken(StubUser user, string nonce, TokenFaults faults)
    {
        var claims = new Dictionary<string, object> { ["sub"] = user.Subject, ["nonce"] = nonce };
        if (user.Name is not null)
        {
            claims["name"] = user.Name;
        }

        if (user.PreferredUsername is not null)
        {
            claims["preferred_username"] = user.PreferredUsername;
        }

        if (user.GivenName is not null)
        {
            claims["given_name"] = user.GivenName;
        }

        if (user.FamilyName is not null)
        {
            claims["family_name"] = user.FamilyName;
        }

        if (user.Email is not null)
        {
            claims["email"] = user.Email;
        }

        if (user.Groups.Length > 0)
        {
            claims[GroupClaim] = user.Groups;
        }

        return Sign(claims, ClientId, faults);
    }

    private string Sign(Dictionary<string, object> claims, string audience, TokenFaults faults)
    {
        var now = DateTime.UtcNow;
        var issuedAt = faults.Expired ? now.AddHours(-2) : now;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = faults.Issuer ?? Issuer,
            Audience = faults.Audience ?? audience,
            Claims = claims,
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = issuedAt.AddMinutes(5),
            SigningCredentials = faults.NotSigned ? null
                : faults.SignedWithThePublicKey ? new SigningCredentials(new SymmetricSecurityKey(Encoding.ASCII.GetBytes(_key.Rsa.ExportSubjectPublicKeyInfoPem())) { KeyId = _key.KeyId }, SecurityAlgorithms.HmacSha256)
                : new SigningCredentials(faults.SignedByAnotherKey ? _otherKey : _key, SecurityAlgorithms.RsaSha256),
        });
    }

    private static RsaSecurityKey PublicPart(RsaSecurityKey key) =>
        new(key.Rsa.ExportParameters(includePrivateParameters: false)) { KeyId = key.KeyId };

    private static HttpResponseMessage Json(object body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _key.Rsa.Dispose();
            _otherKey.Rsa.Dispose();
        }

        base.Dispose(disposing);
    }
}

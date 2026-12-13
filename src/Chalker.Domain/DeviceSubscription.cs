using System.Buffers.Text;

namespace Chalker.Domain;

/// <summary>Where one device of an athlete receives Web Push notifications (ADR 0027), as its browser gave it.</summary>
public sealed class DeviceSubscription
{
    public const int EndpointMaxLength = 2048;

    /// <summary>
    /// The push services of Google (Chrome, Brave), Mozilla, Apple and Microsoft. The server posts to the address
    /// a browser sends, so it posts nowhere else.
    /// </summary>
    private static readonly string[] Hosts = ["fcm.googleapis.com"];
    private static readonly string[] Domains = [".push.services.mozilla.com", ".push.apple.com", ".notify.windows.com"];

    /// <summary>For EF Core, which reads the properties.</summary>
    private DeviceSubscription()
    {
    }

    private DeviceSubscription(string endpoint, string p256dh, string auth, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        Endpoint = endpoint;
        P256dh = p256dh;
        Auth = auth;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public string Endpoint { get; private set; } = "";

    /// <summary>The device's public key, base64url.</summary>
    public string P256dh { get; private set; } = "";

    /// <summary>The device's authentication secret, base64url.</summary>
    public string Auth { get; private set; } = "";

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>A subscription from what the browser posted, or null when any part of it is not acceptable.</summary>
    public static DeviceSubscription? Create(string? endpoint, string? p256dh, string? auth, DateTimeOffset now) =>
        IsPushService(endpoint) && IsBase64Url(p256dh, 65) && IsBase64Url(auth, 16)
            ? new DeviceSubscription(endpoint!, p256dh!, auth!, now)
            : null;

    /// <summary>Takes the keys a browser sends again for an address already known.</summary>
    public void Renew(DeviceSubscription latest) => (P256dh, Auth) = (latest.P256dh, latest.Auth);

    /// <summary>An HTTPS address, on the default port and without credentials, of a known push service.</summary>
    public static bool IsPushService(string? endpoint) =>
        endpoint is { Length: <= EndpointMaxLength }
        && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && (Hosts.Contains(uri.IdnHost) || Domains.Any(d => uri.IdnHost.EndsWith(d, StringComparison.Ordinal)));

    private static bool IsBase64Url(string? value, int bytes) =>
        value is not null && Base64Url.IsValid(value, out var length) && length == bytes;
}

using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Chalker.Web.Operations;

/// <summary>
/// The code of a brand, encrypted on its way through the phone (ADR 0069): neither brand ties a code to our proof, so with
/// the code itself another member could attach it to a sign-in of their own. It holds the <c>state</c>, and lasts 2 minutes.
/// </summary>
internal sealed class RelayCodes(IDataProtectionProvider protection, TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    private readonly IDataProtector _protector = protection.CreateProtector("Chalker.Relay.Code.v1");

    public string Seal(string state, string code) =>
        _protector.Protect(JsonSerializer.Serialize(new Content(state, code, time.GetUtcNow() + Lifetime)));

    /// <summary>The code, or null when it was not sealed here for this <c>state</c>, or too long ago.</summary>
    public string? Open(string state, string sealedCode)
    {
        try
        {
            // The end is ours rather than that of ITimeLimitedDataProtector, which reads the clock of the machine.
            var content = JsonSerializer.Deserialize<Content>(_protector.Unprotect(sealedCode))!;
            return content.State == state && content.Ends > time.GetUtcNow() ? content.Code : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private sealed record Content(string State, string Code, DateTimeOffset Ends);
}

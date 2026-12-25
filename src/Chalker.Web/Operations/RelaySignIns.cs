using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Chalker.Web.Operations;

/// <summary>
/// The sign-ins to a brand under way (ADR 0069), in memory only: a restart loses them, and the athlete starts again. Each
/// accepts one return and one exchange.
/// </summary>
internal sealed class RelaySignIns(TimeProvider time)
{
    /// <summary>From the consent address given to the exchange.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private const int StateBytes = 32;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, SignIn> _byState = new(StringComparer.Ordinal);

    /// <summary>Remembers a sign-in, and gives the <c>state</c> that names it.</summary>
    public string Begin(Guid athlete, RelayBrand brand, byte[] proofHash)
    {
        var state = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(StateBytes));
        var now = time.GetUtcNow();
        lock (_lock)
        {
            foreach (var (old, _) in _byState.Where(s => s.Value.Ends <= now).ToList())
            {
                _byState.Remove(old);
            }

            _byState.Add(state, new(athlete, brand, proofHash, now + Lifetime));
        }

        return state;
    }

    /// <summary>
    /// True once for each sign-in: a second return could slip the code of somebody else into it. Without a code
    /// (<paramref name="withCode"/>), the sign-in ends there.
    /// </summary>
    public bool Return(string state, RelayBrand brand, bool withCode)
    {
        lock (_lock)
        {
            if (Find(state) is not { Returned: false } signIn || signIn.Brand != brand)
            {
                return false;
            }

            signIn.Returned = true;
            if (!withCode)
            {
                _byState.Remove(state);
            }

            return true;
        }
    }

    /// <summary>
    /// Ends the sign-in and gives true, once, to the athlete who began it, for the same brand and with the proof whose hash
    /// they gave. Anyone else changes nothing.
    /// </summary>
    public bool Finish(string state, Guid athlete, RelayBrand brand, string proof)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(proof));
        lock (_lock)
        {
            return Find(state) is { Returned: true } signIn
                && signIn.Athlete == athlete
                && signIn.Brand == brand
                && CryptographicOperations.FixedTimeEquals(signIn.ProofHash, hash)
                && _byState.Remove(state);
        }
    }

    private SignIn? Find(string state) =>
        _byState.TryGetValue(state, out var signIn) && signIn.Ends > time.GetUtcNow() ? signIn : null;

    private sealed record SignIn(Guid Athlete, RelayBrand Brand, byte[] ProofHash, DateTimeOffset Ends)
    {
        public bool Returned { get; set; }
    }
}

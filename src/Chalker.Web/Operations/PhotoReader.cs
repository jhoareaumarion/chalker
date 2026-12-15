using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chalker.Web.Operations;

/// <summary>What the model read on the board: the blocks of the session, in board order (ADR 0041).</summary>
public sealed record BoardReading(IReadOnlyList<BoardBlock> Blocks);

/// <summary>One block of the board. <c>Kind</c> is amrap, for_time, emom, strength, renfo or free; <c>Text</c> is what the board says, as written. The parameters are those the board gives for the kind: AMRAP duration, For Time cap, EMOM interval length and count (#426).</summary>
public sealed record BoardBlock(string Kind, string Text, int? DurationMinutes = null, int? CapMinutes = null, int? IntervalSeconds = null, int? IntervalCount = null, IReadOnlyList<BoardMovement>? Movements = null, BoardAthlete? Athlete = null);

/// <summary>One movement of a block as the board writes it (#427): its name as written and the reps of each set (21-15-9 is three sets).</summary>
public sealed record BoardMovement(string Name, IReadOnlyList<int>? Reps = null);

/// <summary>
/// The entry of the board that carries the athlete's first name (#428): the name as written, how many entries of the
/// block carry it, and the result and loads written next to it. Other athletes' entries are never asked for.
/// </summary>
public sealed record BoardAthlete(string? Label, int Count, BoardScore? Score);

/// <summary>The result next to the athlete's name: AMRAP rounds and extra reps, For Time seconds or the reps at the cap, EMOM intervals; a load for the block and the loads written for named movements.</summary>
public sealed record BoardScore(int? Rounds = null, int? ExtraReps = null, int? TimeSeconds = null, bool? Capped = null, int? RepsAtCap = null, bool? AllIntervals = null, int? IntervalsCompleted = null, decimal? LoadKg = null, IReadOnlyList<BoardLoad>? Loads = null, IReadOnlyList<BoardAdaptation>? Adaptations = null);

public sealed record BoardLoad(string Movement, decimal LoadKg);

/// <summary>A movement written next to my score in place of the one of the board (#432): "box pull-up" for "pull-up".</summary>
public sealed record BoardAdaptation(string Movement, string Replacement);

/// <summary>Reads a photo of the whiteboard through an OpenAI-compatible service (ADR 0041). The photo is never kept or logged.</summary>
internal sealed class PhotoReader(HttpClient http, ChalkerSettings settings, PhotoToken token, ILogger<PhotoReader> logger)
{
    public const string Instructions =
        "You read a photo of a CrossFit box whiteboard. Answer with JSON only: {\"blocks\":[{\"kind\":\"amrap|for_time|emom|strength|renfo|free\",\"text\":\"...\",\"durationMinutes\":null,\"capMinutes\":null,\"intervalSeconds\":null,\"intervalCount\":null,\"movements\":[{\"name\":\"...\",\"reps\":[21,15,9]}],\"athlete\":null}]}. " +
        "durationMinutes: the length of an AMRAP in minutes. capMinutes: the time cap of a For Time in minutes. intervalSeconds and intervalCount: the length of one interval in seconds and the number of intervals of an EMOM (\"EMOM 12\" is 60 seconds, 12 intervals; \"E2MOM 10\" is 120 seconds, 5 intervals). Use null for what the board does not say. movements: the movements of the block in order, each with its name as written on the board (abbreviations as written), the reps of each set (\"21-15-9\" is [21,15,9]; one number for one set; null when there are no reps, as for a distance or calories), Leave movements empty for a block that lists none. " +
        "One block per part of the session, in board order. \"text\" is everything the board says for that block, as written, one line per line of the board, " +
        "including the prescriptions (loads for men and women, levels such as Rx, Inter, Beginner). Do not put the scores or names of athletes in \"text\". " +
        "athlete: when the user message gives the athlete\u0027s first name, look in each block for the entries of the board that carry that first name (ignore case and accents) and answer {\"label\":\"the name as written\",\"count\":number of entries of the block carrying it,\"score\":{\"rounds\":null,\"extraReps\":null,\"timeSeconds\":null,\"capped\":null,\"repsAtCap\":null,\"allIntervals\":null,\"intervalsCompleted\":null,\"loadKg\":null,\"loads\":[{\"movement\":\"name as written in movements\",\"loadKg\":0}],\"adaptations\":[{\"movement\":\"name as written in movements\",\"replacement\":\"the movement written next to the name instead\"}]}}; rounds and extraReps for an AMRAP (\"5+12\" is 5 rounds and 12 reps), timeSeconds for a For Time finished, capped true with repsAtCap when the time cap was hit, allIntervals and intervalsCompleted for an EMOM, loadKg for a load written next to the name that applies to the whole block, loads for a load written for one movement (convert pounds to kilograms), adaptations when the entry says it did another movement in place of one of the block (for example \"box pull-up\" for \"pull-up\"). Use null for what is not written next to that name. Never report any other athlete\u0027s entry; athlete is null when the first name is not on the block. " +
        "Use \"free\" when the type is unclear. If the photo is not a whiteboard with a workout, answer {\"blocks\":[]}.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The reading, or null when the service refused, failed, took too long or answered something unusable. Nothing about the photo or the answer is logged.</summary>
    public async Task<BoardReading?> Read(byte[] photo, string contentType, string? firstName, CancellationToken cancellationToken)
    {
        var options = settings.PhotoReading!;
        var uri = new Uri(options.BaseUrl.AbsoluteUri.TrimEnd('/') + "/v1/chat/completions");
        var body = new
        {
            model = options.Model,
            temperature = 0,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new { role = "system", content = Instructions },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = string.IsNullOrWhiteSpace(firstName) ? "No first name." : $"The athlete's first name: {firstName}" },
                        new { type = "image_url", image_url = new { url = $"data:{contentType};base64,{Convert.ToBase64String(photo)}" } },
                    },
                },
            },
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(body) };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            var credential = options.ServiceAccount is { } account ? await token.Get(account, http, timeout.Token) : options.ApiKey;
            if (credential is null)
            {
                return null;
            }

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Photo not read: the service answered {Status}", (int)response.StatusCode);
                return null;
            }

            return Parse(await response.Content.ReadAsStringAsync(timeout.Token));
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            logger.LogWarning("Photo not read: {Reason}", e.GetType().Name);
            return null;
        }
    }

    /// <summary>The reading inside a chat-completion answer; null when it is not what the instructions asked for.</summary>
    public static BoardReading? Parse(string completion)
    {
        using var document = JsonDocument.Parse(completion);
        if (!document.RootElement.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0
            || !choices[0].TryGetProperty("message", out var message) || !message.TryGetProperty("content", out var content)
            || content.GetString() is not { } text)
        {
            return null;
        }

        text = text.Trim();
        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            text = text.Trim('`');
            text = text.StartsWith("json", StringComparison.OrdinalIgnoreCase) ? text[4..] : text;
        }

        var answer = JsonSerializer.Deserialize<Answer>(text, Json);
        var blocks = answer?.Blocks?
            .Where(b => !string.IsNullOrWhiteSpace(b.Text))
            .Select(b => new BoardBlock(Kinds.Contains(b.Kind ?? "") ? b.Kind! : "free", b.Text!.Trim(), b.DurationMinutes, b.CapMinutes, b.IntervalSeconds, b.IntervalCount, b.Movements?.Where(m => !string.IsNullOrWhiteSpace(m.Name)).Select(m => m with { Name = m.Name.Trim() }).ToList(), b.Athlete))
            .ToList();
        return blocks is { Count: > 0 } ? new BoardReading(blocks) : null;
    }

    private static readonly HashSet<string> Kinds = ["amrap", "for_time", "emom", "strength", "renfo", "free"];

    private sealed record Answer([property: JsonPropertyName("blocks")] List<Block>? Blocks);

    private sealed record Block(string? Kind, string? Text, int? DurationMinutes, int? CapMinutes, int? IntervalSeconds, int? IntervalCount, List<BoardMovement>? Movements, BoardAthlete? Athlete);
}

/// <summary>The access token of the Keycloak service account, shared by every reading and kept until shortly before it expires (ADR 0041).</summary>
internal sealed class PhotoToken(TimeProvider time, ILogger<PhotoToken> logger) : IDisposable
{
    private string? _token;
    private DateTimeOffset _expires;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public void Dispose() => _lock.Dispose();

    /// <summary>The token, or null when Keycloak refuses.</summary>
    public async Task<string?> Get(ServiceAccountSettings account, HttpClient http, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && time.GetUtcNow() < _expires)
            {
                return _token;
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, account.TokenUrl)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = account.ClientId,
                    ["client_secret"] = account.ClientSecret,
                }),
            };
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Photo not read: the token endpoint answered {Status}", (int)response.StatusCode);
                return null;
            }

            using var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            _token = answer.RootElement.TryGetProperty("access_token", out var access) ? access.GetString() : null;
            var seconds = answer.RootElement.TryGetProperty("expires_in", out var lifetime) && lifetime.TryGetInt32(out var value) ? value : 60;
            _expires = time.GetUtcNow().AddSeconds(Math.Max(seconds - 30, 0));
            return _token;
        }
        finally
        {
            _lock.Release();
        }
    }
}

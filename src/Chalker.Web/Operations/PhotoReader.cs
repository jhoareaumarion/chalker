using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chalker.Web.Operations;

/// <summary>What the model read on the board: the blocks of the session, in board order (ADR 0041).</summary>
public sealed record BoardReading(IReadOnlyList<BoardBlock> Blocks);

/// <summary>One block of the board. <c>Kind</c> is amrap, for_time, emom, strength, renfo or free; <c>Text</c> is what the board says, as written. The parameters are those the board gives for the kind: AMRAP duration, For Time cap, EMOM interval length and count (#426).</summary>
public sealed record BoardBlock(string Kind, string Text, int? DurationMinutes = null, int? CapMinutes = null, int? IntervalSeconds = null, int? IntervalCount = null, IReadOnlyList<BoardMovement>? Movements = null);

/// <summary>One movement of a block as the board writes it (#427): its name as written, the reps of each set (21-15-9 is three sets), and a load in kilograms only when the board gives one single load.</summary>
public sealed record BoardMovement(string Name, IReadOnlyList<int>? Reps = null, decimal? LoadKg = null);

/// <summary>Reads a photo of the whiteboard through an OpenAI-compatible service (ADR 0041). The photo is never kept or logged.</summary>
internal sealed class PhotoReader(HttpClient http, ChalkerSettings settings, ILogger<PhotoReader> logger)
{
    public const string Instructions =
        "You read a photo of a CrossFit box whiteboard. Answer with JSON only: {\"blocks\":[{\"kind\":\"amrap|for_time|emom|strength|renfo|free\",\"text\":\"...\",\"durationMinutes\":null,\"capMinutes\":null,\"intervalSeconds\":null,\"intervalCount\":null,\"movements\":[{\"name\":\"...\",\"reps\":[21,15,9],\"loadKg\":null}]}]}. " +
        "durationMinutes: the length of an AMRAP in minutes. capMinutes: the time cap of a For Time in minutes. intervalSeconds and intervalCount: the length of one interval in seconds and the number of intervals of an EMOM (\"EMOM 12\" is 60 seconds, 12 intervals; \"E2MOM 10\" is 120 seconds, 5 intervals). Use null for what the board does not say. movements: the movements of the block in order, each with its name as written on the board (abbreviations as written), the reps of each set (\"21-15-9\" is [21,15,9]; one number for one set; null when there are no reps, as for a distance or calories), and loadKg only when the board gives one single load for it in kilograms (convert pounds); null when there are several loads (men/women) or none. Leave movements empty for a block that lists none. " +
        "One block per part of the session, in board order. \"text\" is everything the board says for that block, as written, one line per line of the board, " +
        "including the prescriptions (loads for men and women, levels such as Rx, Inter, Beginner). Do not include the scores or names of athletes. " +
        "Use \"free\" when the type is unclear. If the photo is not a whiteboard with a workout, answer {\"blocks\":[]}.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The reading, or null when the service refused, failed, took too long or answered something unusable. Nothing about the photo or the answer is logged.</summary>
    public async Task<BoardReading?> Read(byte[] photo, string contentType, CancellationToken cancellationToken)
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
                        new { type = "image_url", image_url = new { url = $"data:{contentType};base64,{Convert.ToBase64String(photo)}" } },
                    },
                },
            },
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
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
            .Select(b => new BoardBlock(Kinds.Contains(b.Kind ?? "") ? b.Kind! : "free", b.Text!.Trim(), b.DurationMinutes, b.CapMinutes, b.IntervalSeconds, b.IntervalCount, b.Movements?.Where(m => !string.IsNullOrWhiteSpace(m.Name)).Select(m => m with { Name = m.Name.Trim() }).ToList()))
            .ToList();
        return blocks is { Count: > 0 } ? new BoardReading(blocks) : null;
    }

    private static readonly HashSet<string> Kinds = ["amrap", "for_time", "emom", "strength", "renfo", "free"];

    private sealed record Answer([property: JsonPropertyName("blocks")] List<Block>? Blocks);

    private sealed record Block(string? Kind, string? Text, int? DurationMinutes, int? CapMinutes, int? IntervalSeconds, int? IntervalCount, List<BoardMovement>? Movements);
}

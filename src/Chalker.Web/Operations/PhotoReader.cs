using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chalker.Web.Operations;

/// <summary>What the model read on the board: the blocks of the session, in board order (ADR 0041).</summary>
internal sealed record BoardReading(IReadOnlyList<BoardBlock> Blocks);

/// <summary>One block of the board. <c>Kind</c> is amrap, for_time, emom, strength, renfo or free; <c>Text</c> is what the board says, as written.</summary>
internal sealed record BoardBlock(string Kind, string Text);

/// <summary>Reads a photo of the whiteboard through an OpenAI-compatible service (ADR 0041). The photo is never kept or logged.</summary>
internal sealed class PhotoReader(HttpClient http, ChalkerSettings settings, PhotoToken token, ILogger<PhotoReader> logger)
{
    public const string Instructions =
        "You read a photo of a CrossFit box whiteboard. Answer with JSON only: {\"blocks\":[{\"kind\":\"amrap|for_time|emom|strength|renfo|free\",\"text\":\"...\"}]}. " +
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
            .Select(b => new BoardBlock(Kinds.Contains(b.Kind ?? "") ? b.Kind! : "free", b.Text!.Trim()))
            .ToList();
        return blocks is { Count: > 0 } ? new BoardReading(blocks) : null;
    }

    private static readonly HashSet<string> Kinds = ["amrap", "for_time", "emom", "strength", "renfo", "free"];

    private sealed record Answer([property: JsonPropertyName("blocks")] List<Block>? Blocks);

    private sealed record Block(string? Kind, string? Text);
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

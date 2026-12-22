using System.Net;
using System.Text.Json;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chalker.Web.Tests;

/// <summary>The <c>read-photo</c> command (#492), against a stub of the reading service: the real service is not reachable from a test.</summary>
public sealed class ReadPhotoCommandTests : IDisposable
{
    private const string Key = "sk-secret-key";
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    // A folder of its own: other tests and programs write in the shared one at any time.
    private readonly string _folder = Directory.CreateTempSubdirectory("chalker-read-photo-").FullName;
    private readonly string _photo;
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly Stub _service = new();

    public ReadPhotoCommandTests()
    {
        _photo = Path.Combine(_folder, "board.jpg");
        File.WriteAllBytes(_photo, Jpeg);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        _output.Dispose();
        _error.Dispose();
        _service.Dispose();
    }

    [Fact]
    public async Task It_prints_the_name_read_the_name_cleaned_and_the_movement_matched_as_json()
    {
        var code = await Run([_photo], Configured());

        Assert.Equal(0, code);
        using var json = JsonDocument.Parse(_output.ToString());
        var movements = json.RootElement.GetProperty("blocks")[0].GetProperty("movements");
        Assert.Equal("Max DOUBLE UNDERS", movements[0].GetProperty("read").GetString());
        Assert.Equal("DOUBLE UNDERS", movements[0].GetProperty("cleaned").GetString());
        Assert.Equal("Double under", movements[0].GetProperty("matched").GetString());
        Assert.Equal("unknown", movements[1].GetProperty("matched").GetString());
    }

    [Fact]
    public async Task It_prints_the_table_of_the_board_names_template()
    {
        var code = await Run([_photo, "--table"], Configured());

        Assert.Equal(0, code);
        var lines = _output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal("| Name as read | Movement expected (catalogue name, or `unknown`) |", lines[0]);
        Assert.Equal("| `Max DOUBLE UNDERS` | Double under |", lines[2]);
        Assert.Equal("| `Zorglub` | unknown |", lines[3]);
    }

    [Fact]
    public async Task It_sends_the_photo_with_the_key_but_never_prints_the_key_or_the_photo()
    {
        await Run([_photo], Configured());

        var request = Assert.Single(_service.Requests);
        Assert.Equal("Bearer " + Key, request.Authorization);
        Assert.Contains(Convert.ToBase64String(Jpeg), request.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, _output.ToString() + _error, StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToBase64String(Jpeg), _output.ToString() + _error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task It_leaves_no_file_behind_next_to_the_photo()
    {
        await Run([_photo], Configured());

        Assert.Equal([_photo], Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task Without_the_service_settings_it_says_what_to_set_and_exits_2()
    {
        var code = await Run([_photo], new ConfigurationBuilder().Build());

        Assert.Equal(2, code);
        Assert.Contains("Chalker__PhotoReading__BaseUrl", _error.ToString(), StringComparison.Ordinal);
        Assert.Empty(_service.Requests);
    }

    [Fact]
    public async Task A_service_that_refuses_exits_1_without_the_key_in_the_message()
    {
        _service.Answer = HttpStatusCode.Unauthorized;

        var code = await Run([_photo], Configured());

        Assert.Equal(1, code);
        Assert.DoesNotContain(Key, _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Something_that_is_not_a_photo_is_refused_before_any_call()
    {
        File.WriteAllText(_photo, "not an image");

        var code = await Run([_photo], Configured());

        Assert.Equal(2, code);
        Assert.Empty(_service.Requests);
    }

    [Fact]
    public async Task A_large_photo_is_reduced_to_the_setting_before_it_is_sent()
    {
        using (var bitmap = new SkiaSharp.SKBitmap(3200, 2400))
        using (var image = SkiaSharp.SKImage.FromBitmap(bitmap))
        using (var jpeg = image.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 80))
        {
            File.WriteAllBytes(_photo, jpeg.ToArray());
        }

        var code = await Run([_photo], Configured(("Chalker:PhotoReading:MaxImageSide", "800")));

        Assert.Equal(0, code);
        using var request = JsonDocument.Parse(_service.Requests.Single().Body);
        var url = request.RootElement.GetProperty("messages")[1].GetProperty("content")[1].GetProperty("image_url").GetProperty("url").GetString()!;
        Assert.StartsWith("data:image/jpeg;base64,", url, StringComparison.Ordinal);
        using var sent = SkiaSharp.SKBitmap.Decode(Convert.FromBase64String(url["data:image/jpeg;base64,".Length..]));
        Assert.Equal((800, 600), (sent.Width, sent.Height));
    }

    [Fact]
    public async Task A_photo_within_the_setting_is_sent_as_it_is()
    {
        await Run([_photo], Configured());

        using var request = JsonDocument.Parse(_service.Requests.Single().Body);
        var url = request.RootElement.GetProperty("messages")[1].GetProperty("content")[1].GetProperty("image_url").GetProperty("url").GetString()!;
        Assert.Equal(Jpeg, Convert.FromBase64String(url["data:image/jpeg;base64,".Length..]));
    }

    [Fact]
    public async Task The_reading_asks_for_the_least_thinking_and_the_setting_can_change_or_drop_it()
    {
        await Run([_photo], Configured());
        await Run([_photo], Configured(("Chalker:PhotoReading:ReasoningEffort", "minimal")));
        await Run([_photo], Configured(("Chalker:PhotoReading:ReasoningEffort", "off")));

        var efforts = _service.Requests.Select(r => JsonElement.Parse(r.Body).TryGetProperty("reasoning_effort", out var e) ? e.GetString() : null).ToList();
        Assert.Equal(["low", "minimal", null], efforts);
    }

    [Fact]
    public async Task The_duration_and_the_size_sent_are_logged_and_nothing_else()
    {
        var logger = new ListLogger();
        var options = new PhotoReadingSettings(new Uri("http://litellm.test"), Key, "gemini-flash", 1000, 5, 10);
        var settings = new ChalkerSettings(new Uri("http://localhost"), null!, null!, TimeZoneInfo.Utc, [], 0, false, PhotoReading: options);
        using var http = new HttpClient(_service);

        await new PhotoReader(http, settings, logger).Read(Jpeg, "image/jpeg", "Zorglub", TestContext.Current.CancellationToken);

        var line = Assert.Single(logger.Lines);
        Assert.Matches(@"^Photo read in \d+ ms \(7 bytes sent\)$", line);
    }

    private sealed class ListLogger : ILogger<PhotoReader>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception));
    }

    private static IConfiguration Configured(params (string Key, string Value)[] more) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Chalker:PhotoReading:BaseUrl"] = "http://litellm.test",
        ["Chalker:PhotoReading:ApiKey"] = Key,
    }.Concat(more.Select(m => new KeyValuePair<string, string?>(m.Key, m.Value)))).Build();

    private Task<int> Run(string[] args, IConfiguration config) =>
        ReadPhotoCommand.Run(args, config, MovementSeed.LoadCatalogue(), MovementAliases.Load(), BoardNameRules.Load(), _output, _error, NullLogger<PhotoReader>.Instance, _service);

    private sealed class Stub : HttpMessageHandler
    {
        public HttpStatusCode Answer { get; set; } = HttpStatusCode.OK;

        public List<(string Authorization, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.Headers.Authorization?.ToString() ?? "", await request.Content!.ReadAsStringAsync(cancellationToken)));
            var content = "{\"blocks\":[{\"kind\":\"amrap\",\"text\":\"AMRAP 10'\",\"movements\":[{\"name\":\"Max DOUBLE UNDERS\"},{\"name\":\"Zorglub\"},{\"name\":\"Max DOUBLE UNDERS\"}]}]}";
            return new HttpResponseMessage(Answer) { Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } })) };
        }
    }
}

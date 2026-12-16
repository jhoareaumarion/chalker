using System.Text;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Web.Operations;

/// <summary>
/// <c>read-photo &lt;photo&gt; [--table]</c> (#492): reads one photo of a board on a workstation, with the code and the
/// instructions of the app, and prints for each movement the name read, the name after cleaning and the movement
/// matched, as JSON or (<c>--table</c>) as the table of the <c>board-names</c> issue template. The matching uses the
/// seeded catalogue, so no database is needed. Nothing is written to disk, the athlete's first name is not sent and
/// the key is never printed. See docs/how-to/amend-the-board-name-filter.md.
/// </summary>
internal static class ReadPhotoCommand
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static async Task<int> Run(string[] args, IConfiguration config, MovementCatalogue catalogue, MovementAliases aliases, BoardNameRules rules, TextWriter output, TextWriter error, ILogger<PhotoReader> logger, HttpMessageHandler? handler)
    {
        var table = args.Contains("--table");
        if (args.Where(a => a != "--table").ToList() is not [var path])
        {
            error.WriteLine("Usage: read-photo <photo.jpg|png|webp> [--table]");
            return 2;
        }

        var reader = new SettingsReader(config);
        var options = reader.PhotoReading(ignoreEnabled: true);
        try
        {
            reader.ThrowIfInvalid();
        }
        catch (SettingsException e)
        {
            error.WriteLine(e.Message);
            return 2;
        }

        if (options is null)
        {
            error.WriteLine("Set Chalker__PhotoReading__BaseUrl and Chalker__PhotoReading__ApiKey (environment variables or user secrets).");
            return 2;
        }

        if (!File.Exists(path))
        {
            error.WriteLine("No such photo.");
            return 2;
        }

        var photo = await File.ReadAllBytesAsync(path);
        if (photo.Length == 0 || photo.Length > options.MaxImageBytes || PhotoReader.Sniff(photo) is not { } contentType)
        {
            error.WriteLine($"The photo must be a JPEG, PNG or WebP of at most {options.MaxImageBytes} bytes.");
            return 2;
        }

        // The reader only needs the photo-reading group of the settings.
        var settings = new ChalkerSettings(new Uri("http://localhost"), null!, null!, TimeZoneInfo.Utc, [], 0, false, PhotoReading: options);
        using var http = new HttpClient(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var reading = await new PhotoReader(http, settings, logger).Read(photo, contentType, null, CancellationToken.None);
        error.WriteLine($"Read in {(long)System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds} ms ({photo.Length} bytes in the file; the size sent is in the log line).");
        if (reading is null)
        {
            error.WriteLine("The photo was not read (see above). The reading is empty, or the service refused or failed.");
            return 1;
        }

        var choices = new MovementChoices(catalogue.All.Select(m => Movement.Seeded(m.Name, m.IsLift, DateTimeOffset.UnixEpoch)), catalogue);
        var blocks = reading.Blocks.Select(b =>
        {
            var context = b.Text + " " + string.Join(' ', (b.Movements ?? []).Select(m => m.Name));
            var movements = (b.Movements ?? []).Select(m =>
            {
                var cleaned = rules.Clean(m.Name);
                var (found, options) = MovementMatcher.Resolve(cleaned, context, choices, aliases);
                return new ReadMovement(m.Name, cleaned, found?.Name ?? "unknown", [.. options.Select(o => o.Name)]);
            }).ToList();
            return new ReadBlock(b.Kind, b.Text, movements);
        }).ToList();

        output.WriteLine(table ? Table(blocks) : JsonSerializer.Serialize(new { blocks }, Json));
        return 0;
    }

    /// <summary>The table of the <c>board-names</c> template: one row per name read, with the movement expected as the app would have it (to correct by hand).</summary>
    private static string Table(IEnumerable<ReadBlock> blocks)
    {
        var text = new StringBuilder("| Name as read | Movement expected (catalogue name, or `unknown`) |\n| --- | --- |");
        foreach (var m in blocks.SelectMany(b => b.Movements).DistinctBy(m => m.Read))
        {
            var expected = m.Options.Count > 0 ? string.Join(" or ", m.Options) : m.Matched;
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"\n| `{Cell(m.Read)}` | {Cell(expected)} |");
        }

        return text.ToString();
    }

    private static string Cell(string value) => value.Replace("|", "\\|", StringComparison.Ordinal).Replace("`", "'", StringComparison.Ordinal).ReplaceLineEndings(" ");

    private sealed record ReadBlock(string Kind, string Text, IReadOnlyList<ReadMovement> Movements);

    /// <summary><c>Read</c> is the name as the model returned it, <c>Cleaned</c> the name after the rules, <c>Matched</c> the catalogue movement or "unknown", <c>Options</c> the movements offered when the name has several meanings.</summary>
    private sealed record ReadMovement(string Read, string Cleaned, string Matched, IReadOnlyList<string> Options);
}

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>
/// Stands for Open Wearables 0.11.0 (ADR 0058), as its source answers the calls Chalker makes (the contract is in a
/// comment of #832). It keeps every request, refuses one without the key, and can be told to fail.
/// </summary>
public sealed class StubOpenWearables : HttpMessageHandler
{
    public const string Key = "stub-wearables-key-0123456789";
    public const string BaseUrl = "http://open-wearables.test:8000";
    public const string Consent = "https://account.withings.com/oauth2_user/authorize2?client_id=x&state=";
    public const string PolarConsent = "https://flow.polar.com/oauth2/authorization?response_type=code&client_id=x&scope=accesslink.read_all&state=";
    public const string GarminConsent = "https://connect.garmin.com/oauth2Confirm?response_type=code&client_id=x&code_challenge=y&code_challenge_method=S256&state=";

    private readonly ConcurrentQueue<Sent> _requests = new();
    private int _states;

    public sealed record Sent(HttpMethod Method, string PathAndQuery, string? Body, string? Key);

    public IReadOnlyCollection<Sent> Requests => _requests;

    /// <summary>The users created, in order.</summary>
    public ConcurrentQueue<Guid> Users { get; } = new();

    /// <summary>The Withings connection of each user: status and last sync; absent means none.</summary>
    public ConcurrentDictionary<Guid, (string Status, DateTimeOffset? LastSyncedAt)> Connections { get; } = new();

    /// <summary>The Polar connection of each user (#862), as <see cref="Connections"/>.</summary>
    public ConcurrentDictionary<Guid, (string Status, DateTimeOffset? LastSyncedAt)> PolarConnections { get; } = new();

    /// <summary>The Garmin connection of each user (#948), as <see cref="Connections"/>.</summary>
    public ConcurrentDictionary<Guid, (string Status, DateTimeOffset? LastSyncedAt)> GarminConnections { get; } = new();

    /// <summary>The permissions each user gave at Garmin, as Open Wearables keeps them in <c>scope</c>; absent means it knows none.</summary>
    public ConcurrentDictionary<Guid, string> GarminScopes { get; } = new();

    private static readonly string[] Providers = ["withings", "polar", "garmin"];

    private ConcurrentDictionary<Guid, (string Status, DateTimeOffset? LastSyncedAt)> Of(string provider) =>
        provider switch { "polar" => PolarConnections, "garmin" => GarminConnections, _ => Connections };

    /// <summary>The weigh-in values of each user, one row per value, as the timeseries gives them.</summary>
    public ConcurrentDictionary<Guid, List<Sample>> Samples { get; } = new();

    /// <summary>The rows in a page of the timeseries; Open Wearables takes the limit asked, the tests make pages small.</summary>
    public int PageSize { get; set; } = 1000;

    /// <summary>One value of the timeseries: its instant in UTC, the offset of the scale ("+01:00" or null), its type and value.</summary>
    public sealed record Sample(DateTimeOffset Timestamp, string? ZoneOffset, string Type, double Value);

    /// <summary>Adds the values of a weigh-in: the weight, and the fat and muscle mass when given.</summary>
    public void WeighIn(Guid user, DateTimeOffset at, double weight, double? fat = null, double? muscle = null, string? zoneOffset = "+01:00")
    {
        var samples = Samples.GetOrAdd(user, _ => []);
        lock (samples)
        {
            samples.Add(new(at, zoneOffset, "weight", weight));
            if (fat is { } f)
            {
                samples.Add(new(at, zoneOffset, "body_fat_mass", f));
            }

            if (muscle is { } m)
            {
                samples.Add(new(at, zoneOffset, "skeletal_muscle_mass", m));
            }
        }
    }

    /// <summary>
    /// Polar's exercises of each user (#877), whole, as AccessLink gives them through the pass-through: summary, then
    /// <c>samples</c>, <c>heart_rate_zones</c> and <c>route</c>, which the pass-through only returns when asked.
    /// </summary>
    public ConcurrentDictionary<Guid, List<Dictionary<string, object?>>> PolarExercises { get; } = new();

    /// <summary>The nights of each user from Polar, in Open Wearables' common model.</summary>
    public ConcurrentDictionary<Guid, List<Dictionary<string, object?>>> PolarNights { get; } = new();

    /// <summary>The values of each user from Polar (heart rate, RMSSD, breathing rate), as the timeseries gives them.</summary>
    public ConcurrentDictionary<Guid, List<Sample>> PolarSamples { get; } = new();

    /// <summary>Garmin's workouts of each user (#982), in Open Wearables' common model.</summary>
    public ConcurrentDictionary<Guid, List<Dictionary<string, object?>>> GarminWorkouts { get; } = new();

    /// <summary>The nights of each user from Garmin, in the same model.</summary>
    public ConcurrentDictionary<Guid, List<Dictionary<string, object?>>> GarminNights { get; } = new();

    /// <summary>The values of each user from Garmin, as the timeseries gives them.</summary>
    public ConcurrentDictionary<Guid, List<Sample>> GarminSamples { get; } = new();

    /// <summary>The zones of a Garmin workout as <c>fit_parser.py</c> of 0.11.0 numbers them: 0 is below zone 1.</summary>
    public static object GarminZones(params (double Seconds, int? Upper)[] zones) =>
        new { zones = zones.Select((z, i) => new { zone = i, seconds = z.Seconds, max_bpm = z.Upper }).ToArray(), max_hr = (int?)188, threshold_hr = (int?)null };

    /// <summary>Adds a Garmin workout, as Open Wearables 0.11.0 lists it; its row, for a test to change it.</summary>
    public Dictionary<string, object?> GarminWorkout(Guid user, DateTimeOffset start, int minutes = 52, object? zones = null, string? device = "Garmin Forerunner 265", string type = "strength_training", double? distance = null)
    {
        var workout = new Dictionary<string, object?>
        {
            ["id"] = Guid.NewGuid(),
            ["type"] = type,
            ["name"] = "Afternoon Strength",
            ["start_time"] = Instant(start),
            ["end_time"] = Instant(start.AddMinutes(minutes)),
            ["zone_offset"] = "+01:00",
            ["duration_seconds"] = minutes * 60,
            ["source"] = new { provider = "garmin", source = "garmin", device, device_type = "watch" },
            ["calories_kcal"] = 431.0,
            ["steps_count"] = 1203,
            ["distance_meters"] = distance,
            ["avg_heart_rate_bpm"] = 146,
            ["max_heart_rate_bpm"] = 181,
            ["hr_zones"] = zones,
            ["segments"] = new[] { new { start_position_lat = 48.85, start_position_long = 2.35 } },
        };
        Add(GarminWorkouts, user, workout);
        return workout;
    }

    /// <summary>Adds a Garmin night with its heart rate and RMSSD every five minutes; its identifier.</summary>
    public Guid GarminNight(Guid user, DateTimeOffset start, DateTimeOffset end, double rmssd = 48)
    {
        var id = Guid.NewGuid();
        Add(GarminNights, user, new()
        {
            ["id"] = id,
            ["start_time"] = Instant(start),
            ["end_time"] = Instant(end),
            ["zone_offset"] = "+01:00",
            ["source"] = new { provider = "garmin", device = (string?)null },
            ["duration_seconds"] = (int)(end - start).TotalSeconds,
            ["efficiency_percent"] = 91.5,
            ["stages"] = new { deep_minutes = 80 },
            ["is_nap"] = false,
        });
        var samples = GarminSamples.GetOrAdd(user, _ => []);
        lock (samples)
        {
            samples.RemoveAll(s => s.Timestamp >= start && s.Timestamp < end);
            for (var at = start; at < end; at = at.AddMinutes(5))
            {
                samples.Add(new(at, "+01:00", "heart_rate", 51));
                samples.Add(new(at, "+01:00", "heart_rate_variability_rmssd", rmssd));
                samples.Add(new(at, "+01:00", "respiratory_rate", 13.5));
            }
        }

        return id;
    }

    private static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static void Add(ConcurrentDictionary<Guid, List<Dictionary<string, object?>>> all, Guid user, Dictionary<string, object?> row)
    {
        var rows = all.GetOrAdd(user, _ => []);
        lock (rows)
        {
            rows.Add(row);
        }
    }

    private static readonly string[] Detail = ["samples", "heart_rate_zones", "route"];

    /// <summary>
    /// Adds a Polar exercise started at <paramref name="start"/>, on a watch at UTC+1, with its heart rate every second
    /// and, recorded with a chest strap, its RR intervals. The keys of samples and zones have hyphens, as AccessLink
    /// writes them and Open Wearables 0.11.0 passes them through.
    /// </summary>
    public Dictionary<string, object?> PolarExercise(Guid user, string id, DateTimeOffset start, int minutes = 52, int average = 148, bool strap = true, string sport = "OTHER", string? detail = null, double? distance = null)
    {
        var local = start.ToOffset(TimeSpan.FromHours(1));
        var samples = new List<Dictionary<string, object>>
        {
            new() { ["recording-rate"] = 1, ["sample-type"] = "0", ["data"] = "92,95,101,118,131,140,142" },
        };
        if (strap)
        {
            samples.Add(new() { ["recording-rate"] = 0, ["sample-type"] = "11", ["data"] = "652,640,611,597" });
        }

        var exercise = new Dictionary<string, object?>
        {
            ["id"] = id,
            ["upload_time"] = start.AddMinutes(minutes + 5).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            ["device"] = "Polar Vantage V3",
            ["start_time"] = local.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
            ["start_time_utc_offset"] = 60,
            ["duration"] = $"PT{minutes}M",
            ["sport"] = sport,
            ["detailed_sport_info"] = detail,
            ["distance"] = distance,
            ["heart_rate"] = new { average, maximum = 184 },
            ["samples"] = samples,
            // Numbered from 0, with underscores, as AccessLink gives them (#935).
            ["heart_rate_zones"] = new[]
            {
                new Dictionary<string, object> { ["index"] = 0, ["lower_limit"] = 93, ["upper_limit"] = 111, ["in_zone"] = "PT8M" },
                new Dictionary<string, object> { ["index"] = 1, ["lower_limit"] = 111, ["upper_limit"] = 130, ["in_zone"] = "PT10M" },
                new Dictionary<string, object> { ["index"] = 2, ["lower_limit"] = 130, ["upper_limit"] = 148, ["in_zone"] = "PT15M" },
                new Dictionary<string, object> { ["index"] = 3, ["lower_limit"] = 148, ["upper_limit"] = 167, ["in_zone"] = "PT10M50S" },
                new Dictionary<string, object> { ["index"] = 4, ["lower_limit"] = 167, ["upper_limit"] = 185, ["in_zone"] = "PT8M12S" },
            },
            ["route"] = new[] { new { latitude = 48.85, longitude = 2.35, time = "PT0S" } },
        };
        var exercises = PolarExercises.GetOrAdd(user, _ => []);
        lock (exercises)
        {
            exercises.Add(exercise);
        }

        return exercise;
    }

    /// <summary>
    /// Adds a Polar night, with its heart rate, RMSSD and breathing rate every five minutes; its identifier. Without
    /// <paramref name="rmssd"/>, no RMSSD series, as Open Wearables 0.11.0 holds for Polar (#955); without
    /// <paramref name="heartRate"/>, no heart rate either.
    /// </summary>
    public Guid PolarNight(Guid user, DateTimeOffset start, DateTimeOffset end, double? rmssd = 54, bool heartRate = true)
    {
        var id = Guid.NewGuid();
        var nights = PolarNights.GetOrAdd(user, _ => []);
        lock (nights)
        {
            nights.Add(new()
            {
                ["id"] = id,
                ["start_time"] = start.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                ["end_time"] = end.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                ["zone_offset"] = "+01:00",
                ["source"] = new { provider = "polar", device = "Polar Vantage V3" },
                ["duration_seconds"] = (int)(end - start).TotalSeconds,
                ["is_nap"] = false,
            });
        }

        var samples = PolarSamples.GetOrAdd(user, _ => []);
        lock (samples)
        {
            for (var at = start; at < end; at = at.AddMinutes(5))
            {
                if (heartRate)
                {
                    samples.Add(new(at, "+01:00", "heart_rate", 52));
                }

                if (rmssd is { } value)
                {
                    samples.Add(new(at, "+01:00", "heart_rate_variability_rmssd", value));
                }

                samples.Add(new(at, "+01:00", "respiratory_rate", 14.2));
            }
        }

        return id;
    }

    /// <summary>Polar's recovery scores of each user (#955), as Open Wearables 0.11.0 lists them under <c>/health-scores</c>.</summary>
    public ConcurrentDictionary<Guid, List<Dictionary<string, object?>>> PolarRecoveries { get; } = new();

    /// <summary>
    /// Adds Polar's Nightly Recharge of the night the athlete woke up from on <paramref name="day"/>: as Open Wearables
    /// 0.11.0 keeps it, at midnight UTC of that day without an offset, with its components; its identifier.
    /// </summary>
    public Guid PolarRecharge(Guid user, DateOnly day, double rmssd, double heartRate = 50)
    {
        var id = Guid.NewGuid();
        var scores = PolarRecoveries.GetOrAdd(user, _ => []);
        lock (scores)
        {
            scores.Add(new()
            {
                ["id"] = id,
                ["category"] = "recovery",
                ["value"] = null,
                ["qualifier"] = null,
                ["recorded_at"] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00Z",
                ["zone_offset"] = null,
                ["provider"] = "polar",
                ["data_source_id"] = Guid.NewGuid(),
                ["event_record_id"] = null,
                ["components"] = new Dictionary<string, object>
                {
                    ["ans_charge"] = new { value = 3.2, qualifier = (string?)null },
                    ["ans_charge_status"] = new { value = 1, qualifier = (string?)null },
                    ["heart_rate_avg"] = new { value = heartRate, qualifier = (string?)null },
                    ["beat_to_beat_avg"] = new { value = 1100, qualifier = (string?)null },
                    ["breathing_rate_avg"] = new { value = 14.1, qualifier = (string?)null },
                    ["heart_rate_variability_avg"] = new { value = rmssd, qualifier = (string?)null },
                },
            });
        }

        return id;
    }

    /// <summary>The fetches of Withings history of each user (#889), as Open Wearables stores them; a test adds them.</summary>
    public ConcurrentDictionary<Guid, List<HistoryRun>> HistoryRuns { get; } = new();

    /// <summary>A stored fetch of history: its status, when it started and, once over, when it ended.</summary>
    public sealed record HistoryRun(string Status, DateTimeOffset StartedAt, DateTimeOffset? EndedAt);

    /// <summary>Adds a fetch of Withings history of the user.</summary>
    public void History(Guid user, string status, DateTimeOffset startedAt, DateTimeOffset? endedAt = null)
    {
        var runs = HistoryRuns.GetOrAdd(user, _ => []);
        lock (runs)
        {
            runs.Add(new(status, startedAt, endedAt ?? (status == "in_progress" ? null : startedAt.AddMinutes(3))));
        }
    }

    /// <summary>Every state given, the last one last.</summary>
    public ConcurrentQueue<string> States { get; } = new();

    /// <summary>Answers instead of the normal one, by the start of the path ("/api/v1/oauth/withings/callback", "DELETE /api/v1/users/"...).</summary>
    public ConcurrentDictionary<string, Func<HttpResponseMessage>> Faults { get; } = new();

    /// <summary>The address the callback redirects to on success; null redirects to the redirect_uri given at authorize.</summary>
    public string? RedirectUri { get; private set; }

    /// <summary>Awaited before each answer: an Open Wearables, or a Polar, that is slow to answer (#903).</summary>
    public Func<Task>? Delay { get; set; }

    public void Clear() => _requests.Clear();

    public static HttpResponseMessage Throw() => throw new HttpRequestException("Connection refused");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var key = request.Headers.TryGetValues("X-Open-Wearables-API-Key", out var keys) ? keys.Single() : null;
        var path = request.RequestUri!.AbsolutePath;
        var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
        _requests.Enqueue(new(request.Method, request.RequestUri.PathAndQuery, body, key));
        if (Delay is { } delay)
        {
            await delay();
        }

        foreach (var (prefix, fault) in Faults)
        {
            if ((request.Method + " " + path).StartsWith(prefix, StringComparison.Ordinal) || path.StartsWith(prefix, StringComparison.Ordinal))
            {
                return fault();
            }
        }

        if (path is "/api/v1/oauth/withings/callback" or "/api/v1/oauth/polar/callback" or "/api/v1/oauth/garmin/callback")
        {
            // No key is needed here: Withings calls it. A refusal or a state it does not know gives the error page or a 400.
            var known = States.Contains(query["state"] ?? "");
            return known && query["code"] is { Length: > 0 }
                ? Redirect(RedirectUri!)
                : Json(HttpStatusCode.BadRequest, new { detail = "Invalid or expired state" });
        }

        if (key != Key)
        {
            return Json(HttpStatusCode.Unauthorized, new { detail = "Invalid API key" });
        }

        if (request.Method == HttpMethod.Post && path == "/api/v1/users")
        {
            var id = Guid.NewGuid();
            Users.Enqueue(id);
            return Json(HttpStatusCode.Created, new { id, first_name = (string?)null, email = (string?)null });
        }

        if (request.Method == HttpMethod.Get && path is "/api/v1/oauth/withings/authorize" or "/api/v1/oauth/polar/authorize" or "/api/v1/oauth/garmin/authorize")
        {
            var state = $"stub-state-{Interlocked.Increment(ref _states)}-{Guid.NewGuid():N}";
            States.Enqueue(state);
            RedirectUri = query["redirect_uri"];
            return Json(HttpStatusCode.OK, new { authorization_url = path.Split('/')[4] switch { "polar" => PolarConsent, "garmin" => GarminConsent, _ => Consent } + state, state });
        }

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts is ["api", "v1", "users", var user, "connections"] && request.Method == HttpMethod.Get)
        {
            var id = Guid.Parse(user);
            return Json(HttpStatusCode.OK, Providers
                .Where(provider => Of(provider).ContainsKey(id))
                .Select(provider => (provider, c: Of(provider)[id]))
                .Select(p => new { id = Guid.NewGuid(), user_id = id, p.provider, status = p.c.Status, last_synced_at = p.c.LastSyncedAt, scope = p.provider == "garmin" ? GarminScopes.GetValueOrDefault(id) : null })
                .ToArray());
        }

        if (parts is ["api", "v1", "users", var reader, "timeseries"] && request.Method == HttpMethod.Get)
        {
            // As Open Wearables 0.11.0: start included, end excluded, the types and the provider asked, sorted by time,
            // then a page at a time with an opaque cursor. An unknown user answers 200 and empty.
            var (start, end) = (DateTimeOffset.Parse(query["start_time"]!, CultureInfo.InvariantCulture), DateTimeOffset.Parse(query["end_time"]!, CultureInfo.InvariantCulture));
            var types = query.GetValues("types") ?? [];
            List<Sample> all;
            var samples = (query["provider"] switch { "withings" => Samples, "polar" => PolarSamples, "garmin" => GarminSamples, _ => new() }).GetValueOrDefault(Guid.Parse(reader)) ?? [];
            lock (samples)
            {
                all = [.. samples.Where(v => v.Timestamp >= start && v.Timestamp < end && types.Contains(v.Type)).OrderBy(v => v.Timestamp)];
            }

            var from = query["cursor"] is { } cursor ? int.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(cursor)), CultureInfo.InvariantCulture) : 0;
            var page = all.Skip(from).Take(Math.Min(PageSize, int.Parse(query["limit"]!, CultureInfo.InvariantCulture))).ToList();
            var more = from + page.Count < all.Count;
            return Json(HttpStatusCode.OK, new
            {
                data = page.Select(v => new { timestamp = v.Timestamp.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture), zone_offset = v.ZoneOffset, type = v.Type, value = v.Value, unit = "kg" }),
                pagination = new { next_cursor = more ? Convert.ToBase64String(Encoding.UTF8.GetBytes((from + page.Count).ToString(CultureInfo.InvariantCulture))) : null, previous_cursor = (string?)null, has_more = more, total_count = all.Count },
                metadata = new { resolution = "raw", sample_count = page.Count },
            });
        }

        if (parts is ["api", "v1", "providers", "withings" or "polar", "users", var historian, "sync", "historical"] && request.Method == HttpMethod.Post)
        {
            // As Open Wearables 0.11.0: the fetch is queued and the answer comes at once; days from 1 to 3650.
            var days = int.Parse(query["days"] ?? "90", CultureInfo.InvariantCulture);
            if (days is < 1 or > 3650)
            {
                return Json(HttpStatusCode.UnprocessableEntity, new { detail = "days" });
            }

            return Json(HttpStatusCode.OK, new { success = true, provider = parts[3], user_id = historian, method = "pull_api", task_id = Guid.NewGuid(), message = $"Historical sync queued for {days} days of {parts[3]} data.", days });
        }

        if (parts is ["api", "v1", "users", var synced, "sync", "history"] && request.Method == HttpMethod.Get)
        {
            // Stored runs, newest first, started at or after `since`, of the scope and provider asked.
            var since = query["since"] is { } s ? DateTimeOffset.Parse(s, CultureInfo.InvariantCulture) : DateTimeOffset.MinValue;
            var runs = query["provider"] == "withings" && query["scope"] == "historical" ? HistoryRuns.GetValueOrDefault(Guid.Parse(synced)) ?? [] : [];
            List<HistoryRun> found;
            lock (runs)
            {
                found = [.. runs.Where(r => r.StartedAt >= since).OrderByDescending(r => r.StartedAt)];
            }

            return Json(HttpStatusCode.OK, found.Select(r => new
            {
                run_key = Guid.NewGuid().ToString(),
                user_id = synced,
                provider = "withings",
                source = "pull",
                scope = "historical",
                status = r.Status,
                started_at = r.StartedAt,
                ended_at = r.EndedAt,
                items_inserted = 0,
                items_updated = 0,
            }));
        }

        if (parts is ["api", "v1", "providers", "polar", "users", var athlete, "workouts", ..] && request.Method == HttpMethod.Get)
        {
            // As Open Wearables 0.11.0 passes AccessLink through: the list, or one exercise; samples, zones and route
            // only when asked. An unknown exercise is a 404.
            var exercises = PolarExercises.GetValueOrDefault(Guid.Parse(athlete)) ?? [];
            List<Dictionary<string, object?>> asked;
            lock (exercises)
            {
                asked = [.. exercises.Select(e => e.Where(p => !Detail.Contains(p.Key) || query[p.Key == "heart_rate_zones" ? "zones" : p.Key] == "true").ToDictionary())];
            }

            if (parts.Length == 7)
            {
                return Json(HttpStatusCode.OK, asked);
            }

            var one = asked.SingleOrDefault(e => (string)e["id"]! == Uri.UnescapeDataString(parts[7]));
            return one is null ? Json(HttpStatusCode.NotFound, new { detail = "Not Found" }) : Json(HttpStatusCode.OK, one);
        }

        if (parts is ["api", "v1", "users", var sleeper, "events", "sleep" or "workouts"] && request.Method == HttpMethod.Get)
        {
            // Sessions that start between the two dates, from the provider asked, a page at a time; the zones and the
            // segments of a workout only when asked.
            var (start, end) = (DateTimeOffset.Parse(query["start_date"]!, CultureInfo.InvariantCulture), DateTimeOffset.Parse(query["end_date"]!, CultureInfo.InvariantCulture));
            var nights = ((query["provider"], parts[5]) switch { ("polar", "sleep") => PolarNights, ("garmin", "sleep") => GarminNights, ("garmin", "workouts") => GarminWorkouts, _ => new() }).GetValueOrDefault(Guid.Parse(sleeper)) ?? [];
            List<Dictionary<string, object?>> all;
            lock (nights)
            {
                all = [.. nights.Select(n => n.Where(p => p.Key is not ("hr_zones" or "segments") || (query.GetValues("include") ?? []).Contains(p.Key == "hr_zones" ? "zones" : p.Key)).ToDictionary()).Where(n => DateTimeOffset.Parse((string)n["start_time"]!, CultureInfo.InvariantCulture) is var at && at >= start && at < end)];
            }

            var from = query["cursor"] is { } cursor ? int.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(cursor)), CultureInfo.InvariantCulture) : 0;
            var page = all.Skip(from).Take(Math.Min(PageSize, int.Parse(query["limit"]!, CultureInfo.InvariantCulture))).ToList();
            var more = from + page.Count < all.Count;
            return Json(HttpStatusCode.OK, new
            {
                data = page,
                pagination = new { next_cursor = more ? Convert.ToBase64String(Encoding.UTF8.GetBytes((from + page.Count).ToString(CultureInfo.InvariantCulture))) : null, previous_cursor = (string?)null, has_more = more, total_count = all.Count },
                metadata = new { sample_count = page.Count },
            });
        }

        if (parts is ["api", "v1", "users", var scored, "health-scores"] && request.Method == HttpMethod.Get)
        {
            // As Open Wearables 0.11.0: recorded between the two dates, of the category and provider asked, newest first,
            // a page at a time by limit and offset; no cursor.
            var (start, end) = (DateTimeOffset.Parse(query["start_date"]!, CultureInfo.InvariantCulture), DateTimeOffset.Parse(query["end_date"]!, CultureInfo.InvariantCulture));
            var scores = query["provider"] == "polar" && query["category"] == "recovery" ? PolarRecoveries.GetValueOrDefault(Guid.Parse(scored)) ?? [] : [];
            List<Dictionary<string, object?>> all;
            lock (scores)
            {
                all = [.. scores
                    .Select(s => (Score: s, At: DateTimeOffset.Parse((string)s["recorded_at"]!, CultureInfo.InvariantCulture)))
                    .Where(s => s.At >= start && s.At <= end)
                    .OrderByDescending(s => s.At)
                    .Select(s => s.Score)];
            }

            var from = int.Parse(query["offset"] ?? "0", CultureInfo.InvariantCulture);
            var page = all.Skip(from).Take(Math.Min(PageSize, int.Parse(query["limit"] ?? "50", CultureInfo.InvariantCulture))).ToList();
            return Json(HttpStatusCode.OK, new
            {
                data = page,
                pagination = new { next_cursor = (string?)null, previous_cursor = (string?)null, has_more = from + page.Count < all.Count, total_count = all.Count },
                metadata = new { sample_count = page.Count },
            });
        }

        if (parts is ["api", "v1", "users", var owner, "connections", "withings" or "polar" or "garmin", "data"] && request.Method == HttpMethod.Delete)
        {
            var id = Guid.Parse(owner);
            var connections = Of(parts[5]);
            if (!connections.TryGetValue(id, out var c))
            {
                return Json(HttpStatusCode.NotFound, new { detail = "Not found" });
            }

            connections[id] = ("revoked", c.LastSyncedAt);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (parts is ["api", "v1", "users", var deleted] && request.Method == HttpMethod.Delete)
        {
            Connections.TryRemove(Guid.Parse(deleted), out _);
            PolarConnections.TryRemove(Guid.Parse(deleted), out _);
            GarminConnections.TryRemove(Guid.Parse(deleted), out _);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        return Json(HttpStatusCode.NotFound, new { detail = "Not Found" });
    }

    /// <summary>The callback of Open Wearables after it has saved the tokens.</summary>
    public static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.SeeOther);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, object value) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
}

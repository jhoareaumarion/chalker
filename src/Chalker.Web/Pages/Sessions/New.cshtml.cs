using Chalker.Web.Operations;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Sessions;

/// <summary>Log a training session (#26), with the current date and time to start with.</summary>
internal sealed class NewModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, ChalkerSettings settings, PhotoReader reader, PhotoReadLimit limit, MovementAliases aliases, BoardNameRules nameRules) : SessionFormModel(db, clock, catalogue, time, dataRequests)
{
    /// <summary>Photo import is on (ADR 0041): the script offers it, and the handler answers.</summary>
    public bool PhotoImport => settings.PhotoReading is not null;

    public override (string Heading, string Submit) Texts => ("New.Title", "New.Submit");

    public override bool CanPlan => true;

    public override bool FollowsDate => true;

    /// <summary>« Renfo libre » (ADR 0052): the empty form, its first part a Renfo. Any other type is ignored.</summary>
    private bool Renfo => Request.Query["type"] == "accessory";

    /// <summary>Filled from one of my sessions or from a photo, not reached through the two pages of choice.</summary>
    private bool Filled => Guid.TryParse(Request.Query["from"], out _) || Request.Query.ContainsKey("handler");

    public override string? Eyebrow => Request.Query.ContainsKey("benchmark") ? "New.Eyebrow.Benchmark"
        : Renfo ? "New.Eyebrow.Renfo"
        : Filled ? null
        : "New.Eyebrow.Free";

    /// <summary>The back arrow leads to the step before (ADR 0052): the version of the benchmark, or the page of choice.</summary>
    public override string FormBackUrl =>
        Benchmarks.Find(Request.Query["benchmark"].ToString()) is { } found && BenchmarkCatalogue.LevelFromCode(Request.Query["version"].ToString()) is { } level
            ? Request.Carry(BenchmarkPages.Versions(found.Key, level))
        : Renfo ? Request.Carry(ChoicePages.Kind)
        : Filled ? base.FormBackUrl
        : Request.Carry(ChoicePages.Wod);

    /// <summary>
    /// <c>?from=id</c> starts from the parts of one of my sessions (#402), nothing saved until I confirm. Without a
    /// scored part (AMRAP, For Time, EMOM) it is for the next day at the time of the source, which makes it a plan;
    /// with one it starts now, to log a WOD done again. Another athlete's session starts an empty form.
    /// </summary>
    /// <summary>
    /// <c>?benchmark=fran&amp;version=rx</c> fills the form with a benchmark's version (#601, ADR 0047), the loads being
    /// the athlete's choice of « Homme » or « Femme »: without one, or for a benchmark or version unknown, the pages that
    /// choose lead there. Nothing is saved until the session is.
    /// </summary>
    public async Task<IActionResult> OnGetAsync(Guid? from = null, string? benchmark = null, string? version = null)
    {
        await Prepare();
        Date = LocalNow;
        if (Renfo)
        {
            Parts = [new PartForm { Type = "accessory" }];
        }

        if (benchmark is not null || version is not null)
        {
            if (Benchmarks.Find(benchmark) is not { } found || BenchmarkCatalogue.LevelFromCode(version) is not { } level)
            {
                return Redirect(Request.Carry(BenchmarkPages.Catalogue));
            }

            if (Athlete?.BenchmarkLoads is not { } loads)
            {
                return Redirect(Request.Carry(BenchmarkPages.Versions(found.Key, level)));
            }

            Parts = [PartForm.ForBenchmark(found, found.Version(level), loads, Choices)];
            FillLines();
            return Page();
        }

        if (from is { } id && await FindWithParts(id) is { } source)
        {
            Parts = [.. source.Parts.OrderBy(p => p.Position).Select(PartForm.CopyOf)];
            FillLines();
            if (!source.Parts.Any(p => p is AmrapPart or ForTimePart or EmomPart))
            {
                Date = LocalNow.Date.AddDays(1).Add(source.PerformedAt.ToTimeSpan());
            }
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await Prepare();
        if (await Submit() is not { } input)
        {
            return Page();
        }

        var session = Session.Create(input, Now);
        Db.Sessions.Add(session);
        var recorded = await PrRecorder.Apply(Db, session, Now);
        await Db.SaveChangesAsync();
        PrRecorder.Tell(TempData, recorded);
        return ShowSession(session);
    }

    /// <summary>
    /// A photo of the whiteboard (ADR 0041, #425): read, then shown as the form to review; nothing is saved here and the
    /// photo is dropped. Whatever goes wrong ends as a message above the empty form.
    /// </summary>
    public async Task<IActionResult> OnPostPhotoAsync(IFormFile? photo, CancellationToken cancellationToken)
    {
        if (settings.PhotoReading is not { } options)
        {
            return NotFound();
        }

        await Prepare();
        Date = LocalNow;
        if (!limit.TryTake(User.AthleteId()!.Value, options.ReadsPerHour))
        {
            PhotoNotice = "Photo.Limit";
            return Page();
        }

        if (photo is null || photo.Length == 0 || photo.Length > options.MaxImageBytes)
        {
            PhotoNotice = photo is { Length: > 0 } ? "Photo.TooBig" : "Photo.Failed";
            return Page();
        }

        byte[] bytes;
        await using (var stream = photo.OpenReadStream())
        {
            bytes = new byte[photo.Length];
            await stream.ReadExactlyAsync(bytes, cancellationToken);
        }

        if (PhotoReader.Sniff(bytes) is not { } contentType)
        {
            PhotoNotice = "Photo.Format";
            return Page();
        }

        if (PhotoDate.TakenAt(bytes) is { } taken && taken <= LocalNow)
        {
            Date = new DateTime(taken.Year, taken.Month, taken.Day, taken.Hour, taken.Minute, 0);
        }

        var firstName = User.FindFirst(ChalkerClaims.GivenName)?.Value?.Trim();
        var reading = await reader.Read(bytes, contentType, firstName, cancellationToken);
        if (reading is null)
        {
            PhotoNotice = "Photo.Failed";
            return Page();
        }

        Parts = [.. reading.Blocks.Take(SessionInput.MaxParts).Select(b => PartFromBlock(b, firstName))];
        FillLines();
        // #521: the extra reps read go over the tiles of the last round, once every line has its quantity.
        foreach (var part in Parts.Where(p => p.Type == "amrap"))
        {
            if (int.TryParse(part.ExtraReps, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var extra) && extra > 0)
            {
                part.SpreadLastRound(extra, Choices);
            }
        }

        return Page();
    }

    /// <summary>
    /// A part of the type read, with the parameters that fit the rules of the part: one that does not is left empty
    /// and the form flags it on saving (#426). The text of the board stays in the description; a Strength part has no
    /// description, so its text goes to its note, and to the notes of the session when it does not fit.
    /// </summary>
    private PartForm PartFromBlock(BoardBlock block, string? firstName)
    {
        var part = TypedPart(block);
        var score = ScoreOf(block, firstName);
        if (block.Kind is "amrap" or "for_time" or "emom" or "renfo")
        {
            var context = block.Text + " " + string.Join(' ', (block.Movements ?? []).Select(m => m.Name));
            foreach (var movement in block.Movements ?? [])
            {
                // A movement read as "max" has no reps to prefill (#489).
                var reps = movement.Max == true ? null : movement.Reps;
                var written = nameRules.Clean(score?.Adaptations?.FirstOrDefault(a => MovementChoices.SearchKey(a.Movement) == MovementChoices.SearchKey(movement.Name))?.Replacement is { Length: > 0 } adapted ? adapted : movement.Name);
                var (found, options) = MovementMatcher.Resolve(written, context, Choices, aliases);
                if (found is not null)
                {
                    part.AddLine(found, reps, LoadOf(score, movement.Name));
                }
                else if (written.Length <= 200)
                {
                    part.Unresolved.Add(new UnresolvedLine
                    {
                        Name = written,
                        Reps = reps is { Count: > 0 } ? string.Join('-', reps) : null,
                        Load = LoadOf(score, movement.Name) is { } kg ? PartForm.Number(kg) : null,
                        Options = [.. options.Select(o => o.Id.ToString())],
                    });
                }
            }
        }

        ApplyScore(part, block, score);
        if (part.Type == "emom" && score is not null)
        {
            // #490: what was read next to my name, said under the result so that I check it.
            part.ReadFromBoard = new ReadEntry(
                block.Athlete!.Label!.Trim(),
                part.TotalReps is null ? null : score.TotalReps,
                [.. (score.Loads ?? []).Select(l => l.LoadKg).Where(kg => kg > 0)],
                [.. (score.Adaptations ?? []).Select(a => a.Replacement?.Trim()).OfType<string>().Where(r => r.Length is > 0 and <= 200)]);
        }

        // #462, ADR 0041: saved as read from a photo, with the block's text as read, while it keeps the type read.
        if (!string.IsNullOrWhiteSpace(block.Text))
        {
            (part.SourceText, part.SourceType) = (block.Text.Length > SessionPart.DescriptionMaxLength ? block.Text[..SessionPart.DescriptionMaxLength] : block.Text, part.Type);
        }

        return part;
    }

    /// <summary>
    /// My entry of a block (#428): used only when the first name Keycloak gives is on the board exactly once, as the
    /// reading reports it and as it is written there (case and accents ignored). Anything else leaves the score empty.
    /// </summary>
    private static BoardScore? ScoreOf(BoardBlock block, string? firstName) =>
        block.Athlete is { Count: 1, Label: { } label, Score: { } score } && !string.IsNullOrWhiteSpace(firstName)
            && MovementChoices.SearchKey(label) == MovementChoices.SearchKey(firstName) ? score : null;

    /// <summary>The load written next to my score for a movement, by the name the board gives it; never one of the board's own loads.</summary>
    private static decimal? LoadOf(BoardScore? score, string movement) =>
        score?.Loads?.FirstOrDefault(l => MovementChoices.SearchKey(l.Movement) == MovementChoices.SearchKey(movement))?.LoadKg;

    /// <summary>The score of the part from my entry; a value outside the rules of the part is left as the form starts, to fill in.</summary>
    private static void ApplyScore(PartForm part, BoardBlock block, BoardScore? score)
    {
        if (score is null)
        {
            return;
        }

        static string? Count(int? value) => value is >= 0 and <= SessionInput.MaxCount ? value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        switch (part.Type)
        {
            // #521: the extra reps also go over the tiles of the last round, once the lines are filled.
            case "amrap":
                part.Rounds = Count(score.Rounds) ?? part.Rounds;
                part.ExtraReps = Count(score.ExtraReps) ?? part.ExtraReps;
                break;
            case "for_time" when score.Capped == true && part.CapMin is not null && score.RepsAtCap is >= 0 and <= SessionInput.MaxCount:
                part.Outcome = "capped";
                part.RepsAtCap = Count(score.RepsAtCap);
                break;
            case "for_time" when score.Capped != true && score.TimeSeconds is >= 1 and <= SessionInput.MaxTimeSeconds:
                part.Outcome = "finished";
                part.TimeMin = (score.TimeSeconds.Value / 60).ToString(System.Globalization.CultureInfo.InvariantCulture);
                part.TimeSec = (score.TimeSeconds.Value % 60).ToString(System.Globalization.CultureInfo.InvariantCulture);
                break;
            // #490, #520: the EMOM result is the total of reps read; without one, the form shows the sum of the sets.
            // The intervals held that the reading may still give are not read any more.
            case "emom" when score.TotalReps is >= 1 and <= SessionInput.MaxCount:
                part.TotalReps = Count(score.TotalReps);
                break;
            default:
                break;
        }
    }

    private PartForm TypedPart(BoardBlock block)
    {
        var text = block.Text.Length > SessionPart.DescriptionMaxLength ? block.Text[..SessionPart.DescriptionMaxLength] : block.Text;
        string? Within(int? value, int min, int max) => value is { } v && v >= min && v <= max ? v.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        switch (block.Kind)
        {
            case "amrap":
                return new PartForm { Type = "amrap", Description = text, DurationMin = Within(block.DurationMinutes, 1, 120) };
            case "for_time":
                return new PartForm { Type = "for_time", Description = text, CapMin = Within(block.CapMinutes, 1, 120) };
            case "emom":
                return new PartForm
                {
                    Type = "emom",
                    Description = text,
                    IntervalSeconds = Within(block.IntervalSeconds, 10, 600) ?? "60",
                    IntervalCount = Within(block.IntervalCount, 1, 120),
                };
            case "renfo":
                return new PartForm { Type = "accessory", Description = text };
            case "strength":
                if (text.Length > StrengthPart.NoteMaxLength)
                {
                    Notes = string.IsNullOrEmpty(Notes) ? text : $"{Notes}\n\n{text}";
                    Notes = Notes.Length > Session.NotesMaxLength ? Notes[..Session.NotesMaxLength] : Notes;
                }

                return new PartForm { Type = "strength", Note = text.Length > StrengthPart.NoteMaxLength ? text[..StrengthPart.NoteMaxLength] : text };
            default:
                return new PartForm { Type = "free_form", Description = text };
        }
    }
}

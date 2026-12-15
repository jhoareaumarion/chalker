using Chalker.Web.Operations;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Sessions;

/// <summary>Log a training session (#26), with the current date and time to start with.</summary>
internal sealed class NewModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, ChalkerSettings settings, PhotoReader reader, PhotoReadLimit limit) : SessionFormModel(db, clock, catalogue, time, dataRequests)
{
    /// <summary>Photo import is on (ADR 0041): the script offers it, and the handler answers.</summary>
    public bool PhotoImport => settings.PhotoReading is not null;

    public override (string Heading, string Submit) Texts => ("New.Title", "New.Submit");

    public override bool CanPlan => true;

    /// <summary>
    /// <c>?from=id</c> starts from the parts of one of my sessions (#402), nothing saved until I confirm. Without a
    /// scored part (AMRAP, For Time, EMOM) it is for the next day at the time of the source, which makes it a plan;
    /// with one, which a plan cannot hold, it starts now. Another athlete's session starts an empty form.
    /// </summary>
    public async Task OnGetAsync(Guid? from = null)
    {
        await Prepare();
        Date = LocalNow;
        if (from is { } id && await FindWithParts(id) is { } source)
        {
            Parts = [.. source.Parts.OrderBy(p => p.Position).Select(PartForm.CopyOf)];
            FillLines();
            if (!source.Parts.Any(p => p is AmrapPart or ForTimePart or EmomPart))
            {
                Date = LocalNow.Date.AddDays(1).Add(source.PerformedAt.ToTimeSpan());
            }
        }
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
        await Db.SaveChangesAsync();
        return await ShowSession(session);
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

        if (Sniff(bytes) is not { } contentType)
        {
            PhotoNotice = "Photo.Format";
            return Page();
        }

        if (PhotoDate.TakenAt(bytes) is { } taken && taken <= LocalNow)
        {
            Date = new DateTime(taken.Year, taken.Month, taken.Day, taken.Hour, taken.Minute, 0);
        }

        var reading = await reader.Read(bytes, contentType, cancellationToken);
        if (reading is null)
        {
            PhotoNotice = "Photo.Failed";
            return Page();
        }

        Parts = [.. reading.Blocks.Take(SessionInput.MaxParts).Select(PartFromBlock)];
        FillLines();
        return Page();
    }

    private static PartForm PartFromBlock(BoardBlock block)
    {
        var text = block.Text.Length > SessionPart.DescriptionMaxLength ? block.Text[..SessionPart.DescriptionMaxLength] : block.Text;
        return new PartForm { Type = "free_form", Description = text };
    }

    private static string? Sniff(byte[] b) => b switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        _ => null,
    };
}

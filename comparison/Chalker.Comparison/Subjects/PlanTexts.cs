using System.Text.Json;

namespace Chalker.Comparison.Subjects;

/// <summary>The texts of the site that the app writes a proposal with (app/src/texts/planText.fr.json), by the same keys.</summary>
internal sealed class PlanTexts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        var texts = SessionTextData.Texts<Web.Resources.Sessions>();
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "app", "src", "texts", "planText.fr.json")));
        // A text of the app only (ADR 0073) is left out: plan-texts.test.ts names it.
        string[] keys = [.. file.RootElement.EnumerateObject().Select(p => p.Name).Where(key => !texts[key].ResourceNotFound)];
        yield return new("planText", new { keys }, () => keys.Select(key => texts[key].Value));
    }
}

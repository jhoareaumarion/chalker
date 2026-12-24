using System.Text.Json;

namespace Chalker.Comparison.Subjects;

/// <summary>The texts of the site that the app writes a proposal with (app/src/texts/planText.fr.json), by the same keys.</summary>
internal sealed class PlanTexts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        var texts = SessionTextData.Texts<Web.Resources.Sessions>();
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "app", "src", "texts", "planText.fr.json")));
        string[] keys = [.. file.RootElement.EnumerateObject().Select(p => p.Name)];
        yield return new("planText", new { keys }, () => keys.Select(key => texts[key] is { ResourceNotFound: false } text ? text.Value : null));
    }
}

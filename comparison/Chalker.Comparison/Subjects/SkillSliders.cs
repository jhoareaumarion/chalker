using Chalker.Web.Pages.Skills;

namespace Chalker.Comparison.Subjects;

/// <summary>What the page of a skill says at each position of its slider, and how many lines can cheer a raised level.</summary>
internal sealed class SkillSliders : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return new("The lines that cheer", new { }, () => SkillModel.Cheers);

        var text = SessionTextData.Texts<Web.Resources.Skills>();
        foreach (var skill in MadeUp.Skills.All)
        {
            yield return new($"The words of {skill.Key}", new { key = skill.Key }, () => text.SliderWords(skill));
        }
    }
}

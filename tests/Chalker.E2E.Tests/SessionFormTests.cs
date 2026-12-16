using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #198: parts, lifts and Strength sets are edited in the browser, with or without a network.
public sealed class SessionFormTests(PostgresServer postgres)
{
    private const string Names =
        "() => [...new FormData(document.querySelector('#session-form')).keys()].filter((name) => !['__RequestVerificationToken', 'Operation', 'Version'].includes(name)).sort()";

    [Fact]
    public async Task Parts_lifts_and_sets_are_edited_offline_and_saved_as_shown()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await phone.CutNetwork();

        await page.Locator("#partie-1").GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync("Mobilité");
        await page.Locator("button[data-act=add-part]").ClickAsync();
        await Assertions.Expect(page.Locator("#p2-h")).ToBeFocusedAsync();
        await page.Locator("#partie-2").GetByRole(AriaRole.Radio, new() { Name = "Force" }).CheckAsync();
        await page.Locator("#p2-fcap-min").FillAsync("10");
        await page.Locator("#p2-lift").SelectOptionAsync(new SelectOptionValue { Label = "Back squat" });
        await page.Locator("#p2-s1-reps").FillAsync("5");
        await page.Locator("#p2-s1-load").FillAsync("80");
        await page.Locator("#p2-addset").ClickAsync();
        await Assertions.Expect(page.Locator("#p2-s2-load")).ToHaveValueAsync("80");
        await page.Locator("#p2-s2-load").FillAsync("90");
        await page.Locator("#p2-addlift").ClickAsync();
        await page.Locator("#p2-lift2").SelectOptionAsync(new SelectOptionValue { Label = "Front squat" });
        await page.Locator("#p2-s3-reps").FillAsync("3");
        await page.Locator("#p2-s3-load").FillAsync("70");
        await page.Locator("#p2-addset").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Retirer la série 3" }).First.ClickAsync();

        // The Force part moves first and keeps what it holds; the free one follows with its own.
        await page.GetByRole(AriaRole.Button, new() { Name = "Monter la partie 2" }).ClickAsync();
        await Assertions.Expect(page.Locator("#p1-h")).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator("#p1-s2-load")).ToHaveValueAsync("90");
        await Assertions.Expect(page.Locator("#p1-s3-load")).ToHaveValueAsync("70");
        await Assertions.Expect(page.Locator("#p2-desc")).ToHaveValueAsync("Mobilité");
        await Assertions.Expect(page.Locator("#partie-2").GetByRole(AriaRole.Radio, new() { Name = "Libre" })).ToBeCheckedAsync();
        await Assertions.Expect(page.Locator("#partie-1").GetByRole(AriaRole.Radio, new() { Name = "Force" })).ToBeCheckedAsync();
        await phone.AssertNoHorizontalScroll();

        // A part added then removed leaves nothing behind.
        await page.Locator("button[data-act=add-part]").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Retirer la partie 3" }).ClickAsync();
        await Assertions.Expect(page.Locator("section.part")).ToHaveCountAsync(2);

        var typed = await page.EvaluateAsync<string[]>(Names);
        await phone.RestoreNetwork();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions*");

        // The form built here and the one the server renders for the same session post the same fields.
        await page.Locator("li.session-fold > details > summary").ClickAsync();
        await page.Locator("li.session-fold .line-menu > summary").ClickAsync();
        await page.Locator("li.session-fold a[href$='/edit']").ClickAsync();
        // The whole form, not only its first parts: the fields are read below (#479).
        await page.WaitForURLAsync("**/edit");
        await Assertions.Expect(page.Locator("#p1-s3-load")).ToHaveValueAsync("70");
        Assert.Equal(typed, await page.EvaluateAsync<string[]>(Names));
    }

    [Fact]
    public async Task Movement_lines_are_picked_and_edited_offline_and_saved_as_shown()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await phone.CutNetwork();
        await page.Locator("#partie-1").GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        await page.Locator("#p1-dur-min").FillAsync("12");
        await page.Locator("#p1-rounds").FillAsync("5");
        var lines = page.Locator("#p1-mv .mv-item");

        await page.Locator("#p1-mv-open").ClickAsync();
        await Assertions.Expect(page.Locator("#p1-pick-h")).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator("#p1-pick [data-add]")).ToBeDisabledAsync();
        foreach (var name in new[] { "Run", "Burpee", "Plank", "Devil press" })
        {
            await Script.Tick(page, name);
        }

        await page.Locator("#p1-pick [data-add]").ClickAsync();
        await Assertions.Expect(lines).ToHaveCountAsync(4);
        await Assertions.Expect(page.Locator("#p1-pick")).ToHaveCountAsync(0);
        // Replacing a movement needs the server, so the lines added offline cannot ask for it.
        await Assertions.Expect(lines.Nth(0).Locator("button[name=Action]")).ToBeDisabledAsync();

        // Listed movements are marked when the picker opens again, and can be added again.
        await page.Locator("#p1-mv-open").ClickAsync();
        await page.Locator("#p1-q").FillAsync("Burpee");
        await Assertions.Expect(page.Locator("#p1-pick li").Filter(new() { Has = page.Locator("input[data-name='Burpee']") })).ToContainTextAsync("déjà dans la partie");
        await page.Locator("input[data-name='Burpee']").CheckAsync();
        await page.Locator("#p1-pick [data-add]").ClickAsync();
        await Assertions.Expect(lines).ToHaveCountAsync(5);

        // Lines come in the order they were ticked: Run, Burpee, Plank, Devil press, then the second Burpee.
        // The dumbbell keeps the weight the catalogue proposes.
        await Assertions.Expect(page.Locator("#p1-mv4-q1-value input:checked")).ToHaveValueAsync("12,5");
        await page.Locator("#p1-mv2-reps").FillAsync("15");
        await lines.Nth(1).Locator("button[data-act=mv-addset]").ClickAsync();
        await page.Locator("#p1-mv2-s2-reps").FillAsync("12");
        await lines.Nth(1).Locator("button[data-act=mv-addset]").ClickAsync();
        await lines.Nth(1).GetByRole(AriaRole.Button, new() { Name = "Retirer la série 2" }).ClickAsync();
        await Assertions.Expect(page.Locator("#p1-mv2-s2-reps")).ToHaveValueAsync("12");
        await Assertions.Expect(lines.Nth(1).Locator("[data-summary]")).ToContainTextAsync("15");
        // #476: Burpee takes no unit, so none of its sets asks for a unit or a value, however many are added; Run does.
        await Assertions.Expect(lines.Nth(1).Locator("select, .mv-unit, .set-value, input[data-f=value]")).ToHaveCountAsync(0);
        await Assertions.Expect(lines.Nth(0).Locator("select[data-unit]")).ToHaveCountAsync(1);

        // The line moves down with its sets; removing the Run leaves the others numbered from 1.
        await lines.Nth(1).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(1).Locator("button[data-act=mv-down]").ClickAsync();
        await Assertions.Expect(page.Locator("#p1-mv3-reps")).ToHaveValueAsync("15");
        await Assertions.Expect(page.Locator("#p1-mv3-s2-reps")).ToHaveValueAsync("12");
        await lines.Nth(0).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(0).Locator("button[data-act=mv-remove]").ClickAsync();
        await Assertions.Expect(lines).ToHaveCountAsync(4);
        await phone.AssertNoHorizontalScroll();

        // A second part, moved above, leaves the lines with theirs.
        await page.Locator("button[data-act=add-part]").ClickAsync();
        await page.Locator("#partie-2").GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p2-desc").FillAsync("Mobilité");
        await page.GetByRole(AriaRole.Button, new() { Name = "Monter la partie 2" }).ClickAsync();
        await Assertions.Expect(page.Locator("#p2-mv2-reps")).ToHaveValueAsync("15");
        await Assertions.Expect(page.Locator("#p2-mv3-q1-value input:checked")).ToHaveValueAsync("12,5");

        // What the picker still sends to the server names the part it is in, wherever that part now is.
        await page.Locator("#p2-mv-open").ClickAsync();
        await Assertions.Expect(page.Locator("#p2-pick button[name=Action]")).ToHaveAttributeAsync("value", "mv-new-2");
        await page.Locator("#p2-pick [data-act=mv-close]").ClickAsync();

        var typed = await page.EvaluateAsync<string[]>(Names);
        await phone.RestoreNetwork();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions*");

        await page.Locator("li.session-fold > details > summary").ClickAsync();
        await page.Locator("li.session-fold .line-menu > summary").ClickAsync();
        await page.Locator("li.session-fold a[href$='/edit']").ClickAsync();
        // The whole form, not only its first parts: the fields are read below (#479).
        await page.WaitForURLAsync("**/edit");
        await Assertions.Expect(page.Locator("#p2-mv2-s2-reps")).ToHaveValueAsync("12");
        Assert.Equal(typed, await page.EvaluateAsync<string[]>(Names));
    }

    // #561: a rest line takes sets like any line, each with its own duration, and the server renders them as built here.
    [Fact]
    public async Task A_rest_line_takes_sets_each_with_its_duration()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await page.Locator("#partie-1").GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        await page.Locator("#p1-dur-min").FillAsync("12");
        await page.Locator("#p1-rounds").FillAsync("5");
        await page.Locator("#p1-mv-open").ClickAsync();
        foreach (var name in new[] { "Rest", "Burpee" })
        {
            await Script.Tick(page, name);
        }

        await page.Locator("#p1-pick [data-add]").ClickAsync();
        var lines = page.Locator("#p1-mv .mv-item");
        await Assertions.Expect(lines).ToHaveCountAsync(2);
        var rest = lines.Nth(0);
        if (await rest.Locator(".mv-fold").GetAttributeAsync("open") is null)
        {
            await rest.Locator(".mv-head").ClickAsync();
        }

        await page.Locator("#p1-mv1-reps").FillAsync("1:00");
        await rest.GetByRole(AriaRole.Button, new() { Name = "Ajouter une série : Rest" }).ClickAsync();
        await page.Locator("#p1-mv1-s2-reps").FillAsync("1:30");
        await rest.GetByRole(AriaRole.Button, new() { Name = "Ajouter une série : Rest" }).ClickAsync();
        await page.Locator("#p1-mv1-s3-reps").FillAsync("2:00");
        await Assertions.Expect(page.GetByLabel("Durée du repos, ligne 1, série 3 (m:ss)")).ToHaveValueAsync("2:00");
        await rest.GetByRole(AriaRole.Button, new() { Name = "Retirer la série 2 de Rest" }).ClickAsync();
        await Assertions.Expect(page.Locator("#p1-mv1-s2-reps")).ToHaveValueAsync("2:00");
        await Assertions.Expect(rest.Locator("[data-summary]")).ToHaveTextAsync("1:00 · 2:00");

        // The rest moves below the Burpee with its sets, renumbered, and still has no tile in the last round.
        await rest.Locator(".line-menu summary").ClickAsync();
        await rest.Locator("button[data-act=mv-down]").ClickAsync();
        await Assertions.Expect(page.Locator("#p1-mv2-reps")).ToHaveValueAsync("1:00");
        await Assertions.Expect(page.Locator("#p1-mv2-s2-reps")).ToHaveValueAsync("2:00");
        await Assertions.Expect(page.Locator("#p1-mv2-s2-reps")).ToHaveAttributeAsync("name", "Parts[0].MoreSets[0].Reps");
        await Assertions.Expect(page.Locator("#partie-1 [data-tiles] > li:visible .tile-name")).ToHaveTextAsync(["Burpee"]);
        await phone.AssertNoHorizontalScroll();

        var typed = await page.EvaluateAsync<string[]>(Names);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions*");
        await page.Locator("li.session-fold > details > summary").ClickAsync();
        await page.Locator("li.session-fold .line-menu > summary").ClickAsync();
        await page.Locator("li.session-fold a[href$='/edit']").ClickAsync();
        await page.WaitForURLAsync("**/edit");
        await Assertions.Expect(page.Locator("#p1-mv2-s2-reps")).ToHaveValueAsync("2:00");
        Assert.Equal(typed, await page.EvaluateAsync<string[]>(Names));
    }

    // #465: the ticked movements are added in the order they were ticked, not in the order of the catalogue.
    [Fact]
    public async Task Ticked_movements_are_added_in_the_order_they_were_ticked()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await page.Locator("#partie-1").GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        await page.Locator("#p1-mv-open").ClickAsync();
        foreach (var name in new[] { "Wall ball", "Plank", "Burpee", "Run" })
        {
            await Script.Tick(page, name);
        }

        // Unticked then ticked again, a movement goes after the others.
        await page.Locator("#p1-q").FillAsync("Plank");
        await page.Locator("input[data-name='Plank']").UncheckAsync();
        await page.Locator("input[data-name='Plank']").CheckAsync();
        await page.Locator("#p1-pick [data-add]").ClickAsync();

        var names = page.Locator("#p1-mv .mv-item");
        await Assertions.Expect(names).ToHaveCountAsync(4);
        Assert.Equal(["Wall ball", "Burpee", "Run", "Plank"], await names.EvaluateAllAsync<string[]>("lines => lines.map((line) => line.dataset.name)"));
    }

    // #470: a line is duplicated just below it, with what is typed in it; the copy is then a line of its own.
    [Fact]
    public async Task A_duplicated_line_is_a_copy_changed_apart_from_its_original()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await page.Locator("#partie-1").GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        await page.Locator("#p1-dur-min").FillAsync("12");
        await page.Locator("#p1-rounds").FillAsync("5");
        await page.Locator("#p1-mv-open").ClickAsync();
        await Assertions.Expect(page.Locator("#p1-pick")).ToContainTextAsync("peut être coché à nouveau");
        foreach (var name in new[] { "Run", "Devil press" })
        {
            await Script.Tick(page, name);
        }

        await page.Locator("#p1-pick [data-add]").ClickAsync();
        var lines = page.Locator("#p1-mv .mv-item");
        await Assertions.Expect(lines).ToHaveCountAsync(2);
        await lines.Nth(1).Locator("button[data-act=mv-addset]").ClickAsync();
        await page.Locator("#p1-mv2-s2-reps").FillAsync("8");
        await page.Locator("#p1-mv2-s2-q1-value input[value='15']").CheckAsync();

        await lines.Nth(1).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(1).GetByRole(AriaRole.Button, new() { Name = "Dupliquer Devil press" }).ClickAsync();
        await Assertions.Expect(lines).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator("#p1-mv3-line")).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator("#p1-mv [role=status]")).ToHaveTextAsync("Devil press dupliqué en ligne 3, avec ses séries. Déplace-le avec ⋯ si besoin.");
        await Assertions.Expect(page.Locator("#p1-mv3-s2-reps")).ToHaveValueAsync("8");
        await Assertions.Expect(page.Locator("#p1-mv3-s2-q1-value input:checked")).ToHaveValueAsync("15");
        await Assertions.Expect(page.Locator("#p1-mv2-s2-q1-value input:checked")).ToHaveValueAsync("15");
        await Assertions.Expect(page.Locator("#p1-mv3-reps")).ToBeHiddenAsync();

        // The copy changes apart; then lines move, are duplicated again and removed, each keeping its own sets.
        await page.Locator("#p1-mv3-line").ClickAsync();
        await page.Locator("#p1-mv3-s2-reps").FillAsync("4");
        await lines.Nth(1).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(1).Locator("button[data-act=mv-up]").ClickAsync();
        await Assertions.Expect(page.Locator("#p1-mv [role=status]")).ToBeHiddenAsync();
        // Its menu stays open where it moved, as after any move.
        await lines.Nth(0).GetByRole(AriaRole.Button, new() { Name = "Dupliquer Devil press" }).ClickAsync();
        await lines.Nth(1).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(1).Locator("button[data-act=mv-remove]").ClickAsync();
        Assert.Equal(["Devil press", "Run", "Devil press"], await lines.EvaluateAllAsync<string[]>("lines => lines.map((line) => line.dataset.name)"));
        await Assertions.Expect(page.Locator("#p1-mv1-s2-reps")).ToHaveValueAsync("8");
        await Assertions.Expect(page.Locator("#p1-mv3-s2-reps")).ToHaveValueAsync("4");
        await phone.AssertNoHorizontalScroll();

        var typed = await page.EvaluateAsync<string[]>(Names);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions*");
        await page.Locator("li.session-fold > details > summary").ClickAsync();
        await page.Locator("li.session-fold .line-menu > summary").ClickAsync();
        await page.Locator("li.session-fold a[href$='/edit']").ClickAsync();
        await Assertions.Expect(page.Locator("#p1-mv1-s2-reps")).ToHaveValueAsync("8");
        await Assertions.Expect(page.Locator("#p1-mv3-s2-reps")).ToHaveValueAsync("4");
        await Assertions.Expect(page.Locator("#p1-mv3-s2-q1-value input:checked")).ToHaveValueAsync("15");
        Assert.Equal(typed, await page.EvaluateAsync<string[]>(Names));
    }

    [Fact]
    public async Task The_times_and_the_tools_stop_at_their_limits()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await page.Locator("#partie-1").GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        var less = page.Locator("#partie-1 button[data-act=less]");
        var more = page.Locator("#partie-1 button[data-act=more]");

        await Assertions.Expect(less).ToBeDisabledAsync();
        await more.ClickAsync();
        await Assertions.Expect(page.Locator("#p1-times")).ToHaveValueAsync("2");
        await Assertions.Expect(less).ToBeEnabledAsync();
        await page.Locator("#p1-times").FillAsync("10");
        await Assertions.Expect(more).ToBeDisabledAsync();

        var add = page.Locator("button[data-act=add-part]");
        for (var i = 0; i < 9; i++)
        {
            await add.ClickAsync();
        }

        await Assertions.Expect(add).ToBeDisabledAsync();
        await Assertions.Expect(page.Locator(".add-part .hint")).ToHaveTextAsync("Une séance a 10 parties au plus.");
    }
}

# 0044. The skill tree declares skills on the first arrival

- Status: accepted by the owner on 2026-12-16; amended on 2026-12-18 by [0047](0047-benchmarks.md) (#707): a first step, « Ton profil », asks « Sexe » before the skills, so the flow has three steps and the skills are step 2; amended on 2026-12-20 by [0057](0057-body-measurements.md) (#836): that step also asks height and weight, which can be left empty
- Date: 2026-12-15
- Issues: #445, for #446, #447 and #448 (epic #444); mockups #451 and #478
- Amends: [architecture rules](../architecture.md) 9 and 12, for this mode only

## Context

On their first arrival, an athlete declares the skills they can already do by tapping the skillset trees (#446), enters the 1RMs they know (#447), then sees a recap (#448). The mockups (`depart-*.html`) were validated by the owner. In them, one tap on a node marks or removes skills at once, with no confirmation step. The tree today is a static SVG drawing whose nodes are links to the skill page (rule 12), and removing an achievement or marking a locked skill goes through a confirmation page (rule 9).

The owner decided on 2026-12-15 that the flow is not reachable again later (#448 amended): once it is done, the athlete changes everything in the app, skills in Skills and maxes in PRs. Step 1 is reached on the first arrival, and from the recap's "Modifier mes skills" right after it.

## Decision

**The first arrival is known at sign-in, and nothing is stored for it.** When `AthleteProvisioning` creates the athlete (the sign-in of #23), the sign-in sets its return URL to step 1 instead of the page asked for. Every later sign-in, and every athlete who already exists, keeps the usual return URL. The athlete can leave through the navigation at any step and is not sent back. No column records that the flow was done or skipped.

**The pages.** `/start/profile` (step 1 since #707, « Sexe », required), `/start/skills/{skillset?}` (step 2, the first skillset when none is given), `/start/maxes` (step 3) and `/start/done` (the recap), under the athlete's own data only (ADR 0005). Before #707 there were two steps, the skills then the maxes; the text below says "step 1" for the skills and "step 2" for the maxes as it was decided, and they are now steps 2 and 3. The welcome page opens `/start/profile`; « Précédent » on the skills goes back to it.

**A node declares through a form, without script.** In this mode the tree is drawn by the same `SkillTreeMarkup` with the same layout, states and skillset picker, inside one `<form method="post">` that carries the antiforgery token. The drawing of a node (rectangle, glyph, text) is `aria-hidden`. Over it, a `foreignObject` of the node's size (98 by 108) holds an HTML `<button name="skill" value="<key>">`. The button carries the role, the label ("Ring dip : acquis", with the goal as on the Skills tree), the visible focus and the target. A reference node (a skill of another skillset) stays a link to that skillset's step-1 tree and declares nothing.

**The page comes back at the node.** The post redirects (post, redirect, get) to `/start/skills/<skillset>?<outcome>#n-<key>`, the button's id. The outcome goes in the query, as `?saved=` does on the lift page: the skill, what was done (marked or removed), and the counts for the status line ("Bar muscle-up acquis ! Avec ses 15 prérequis, dont 6 dans d'autres skillsets.", "Ring dip retiré, avec 2 skills qui en dépendent."). The query only drives the status line: the counts are those computed at the post, and the tree is drawn from the database.

**The cascade is a domain rule**, in `Chalker.Domain` next to `SkillProgress`, tested on its own. Each tap is saved at once, in one transaction:

- *Declare* a skill that is not achieved, locked or not: the skill and every skill it requires, directly or not, in any skillset, that is not yet achieved are set to their goal (`SkillAchievement.Create`, or `Reach` for a started one, which keeps its note), dated today in the athlete's zone (ADR 0043). A started skill tapped becomes achieved.
- *Remove* an achieved skill: its achievement is deleted, and so is that of every achieved skill that requires it, directly or not (`SkillCatalogue.LeadsTo`, transitively). A started dependant keeps its level.

**The recap derives everything; nothing is stored for it.**

- "Declared" skills are the achieved skills that no other achieved skill requires (the tips of what is achieved). The other achieved skills are "prerequisites". This can differ from the taps: tapping Ring row then Bar muscle-up counts Ring row among the prerequisites, which reads right. With no achieved skill, the skills section says "Aucun skill déclaré".
- Step 2 redirects to `/start/done?on=<date>`, the date shared by its records. The recap lists the athlete's 1RM records of the six lifts at that date. Without `on`, the maxes section is left out.
- With no achieved skill and no `on`, both steps were skipped, and the recap redirects to the home page.

**Step 2 uses the rules of "Enregistrer un max" (#40)** for each filled field, and saves all of them or none.

**No table changes.** `docs/reference/data-model.md` is unchanged.

### Exceptions to the architecture rules

- **Rule 12** (each node a link to the skill page): in this mode a node is a button that declares. The drawing, the layout and the one-skillset-at-a-time rule of ADR 0023 are unchanged.
- **Rule 9** (removing an achievement or marking a locked skill is a confirmation step): this mode has no confirmation. It is reached only on the first arrival and from its recap, so what a tap removes was just declared. Everywhere else, Skills keeps its confirmation steps.

## Alternatives considered

- **HTML buttons laid over the SVG.** These would be ordinary page elements, but each one needs a position. That means a `style` attribute (forbidden by rule 4), or one class per row and column that copies the SVG geometry into the CSS. `foreignObject` keeps the geometry in one place. The tree is drawn at its own size on a phone (320 units, `max-width: 100%`), so the old WebKit faults with `foreignObject` in a scaled SVG do not arise.
- **A confirmation step per tap**, as in Skills. Rejected by the validated mockup: declaring a level would take twice as many taps, for skills that were just declared.
- **Storing what was tapped** to split "declared" from "prerequisites" in the recap. It adds a table for one screen seen once; the derived split says the same thing.
- **A flag "onboarding done"** on the athlete. The sign-in already knows when it creates the athlete, and the flow is not offered again.

## Consequences

- An athlete created before this ships never sees the flow.
- Tapping "Modifier mes skills" and then "Continuer" again leads through step 2 again. Filling it twice creates the records twice, as entering the same max twice in PRs would. The PRs are derived, so they stay right.
- The cascade is the only code that removes several achievements at once. Its tests cover both directions and the "other skillsets" count.

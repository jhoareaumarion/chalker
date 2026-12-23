import { PartTabs } from "../src/components/PartTabs";
import { SectionLinks } from "../src/components/SectionLinks";
import type { Examples } from "./example";
import { Held } from "./Held";

const next = "the blocks of a session come in the next pull request";
const navigation = "the navigation of the app is its own issue, #1072";

export default {
  specimen: "navigation",
  leftOut: {
    "s-browse": navigation,
    "s-focus": "ActionBar, in the examples of the actions",
    "s-public": "the pages of the site without an account",
    "s-jump": "the site has no such links any more",
    "s-stack": "classes of the stylesheet, used as they are: .stack-sm, .stack, .stack-lg",
    "s-split": next,
    "s-cal": next,
  },
  examples: [
    {
      section: "s-anchor",
      render: () => (
        <>
          <Held start="s-anchor-content">
            {(shown, show) => (
              <PartTabs
                name="Sections de la séance"
                parts={[
                  { id: "s-anchor-content", text: "Contenu" },
                  { id: "s-anchor-effort", text: "Effort" },
                  { id: "s-anchor-body", text: "Corps" },
                ]}
                shown={shown}
                onShow={show}
              />
            )}
          </Held>
          <h3 className="visually-hidden anchor-target" id="s-anchor-content">
            Contenu
          </h3>
          <p className="anchor-target" id="s-anchor-effort">
            Effort
          </p>
          <p className="anchor-target" id="s-anchor-body">
            Corps
          </p>
        </>
      ),
    },
    {
      section: "s-anchor",
      demo: 1,
      render: () => (
        <SectionLinks
          name="Rubriques d’Haltéro"
          links={[
            { href: "#prs", text: "PR", current: true },
            { href: "#progress", text: "Progrès" },
            { href: "#lifts", text: "Lifts" },
          ]}
        />
      ),
    },
  ],
} satisfies Examples;

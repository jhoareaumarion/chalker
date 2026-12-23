import { Calendar, type CalendarDay } from "../src/components/Calendar";
import { CalendarKey } from "../src/components/CalendarKey";
import { IconLink } from "../src/components/IconLink";
import { List } from "../src/components/List";
import { PartTabs } from "../src/components/PartTabs";
import { Row } from "../src/components/Row";
import { SectionLinks } from "../src/components/SectionLinks";
import { TopBar } from "../src/components/TopBar";
import type { Examples } from "./example";
import { Held } from "./Held";

/** The days of December 2026 that have sessions. */
const sessions: Record<number, Partial<CalendarDay>> = {
  1: { sessions: ["done"] },
  3: { sessions: ["done"] },
  5: { sessions: ["done"] },
  7: { sessions: ["done"], type: "WOD" },
  9: { sessions: ["done"], type: "FORCE" },
  10: { sessions: ["done", "done"] },
  12: { sessions: ["done"], type: "WOD", shown: true },
  13: { sessions: ["planned"], type: "RENFO", today: true },
  16: { sessions: ["planned"], type: "RENFO" },
};
const week = (first: number): CalendarDay[] =>
  [0, 1, 2, 3, 4, 5, 6].map((after) => {
    const day = new Date(Date.UTC(2026, 11, first + after));
    const outside = day.getUTCMonth() !== 11;
    return {
      date: day.toISOString().slice(0, 10),
      number: day.getUTCDate(),
      name: day.toLocaleDateString("fr-FR", { dateStyle: "full", timeZone: "UTC" }),
      href: "#s-cal",
      outside,
      ...(!outside && sessions[first + after]),
    };
  });

export default {
  specimen: "navigation",
  leftOut: {
    "s-focus": "ActionBar, in the examples of the actions",
    "s-public": "the pages of the site without an account",
    "s-jump": "the site has no such links any more",
    "s-stack": "classes of the stylesheet, used as they are: .stack-sm, .stack, .stack-lg",
  },
  examples: [
    {
      section: "s-browse",
      frame: "browse",
      target: ".mainnav",
      without: {
        ".skip-link": "in the frame of the app, App.tsx",
        ".topbar-who": "the app has no account to show there",
        ".page": "its components have their own examples",
      },
      render: () => (
        <TopBar
          tabs={[
            { href: "#home", icon: "i-home", text: "Accueil" },
            { href: "#sessions", icon: "i-sessions", text: "Séances" },
            { href: "#prs", icon: "i-prs", text: "Haltéro", current: true },
            { href: "#skills", icon: "i-skills", text: "Skills" },
            { href: "#profile", icon: "i-profile", text: "Profil" },
          ]}
        />
      ),
    },
    {
      section: "s-split",
      render: () => (
        <List>
          <Row
            href="#s-split"
            start={
              <span className="app-initial" aria-hidden="true">
                P
              </span>
            }
            title="Polar"
            note="Synchro à 18:59"
            action={<IconLink look="danger" icon="i-x" href="#s-split" name="Déconnecter Polar" title="Déconnecter" />}
          />
        </List>
      ),
    },
    {
      section: "s-cal",
      only: ".cal, .cal-key",
      without: {
        ".cal ~ ul": "SessionCard, in the examples of app-components",
        ".title-row": "TitleRow, in the examples of the containers",
      },
      render: () => (
        <>
          <Calendar view="week" period="7 – 13 déc." weeks={[week(7)]} previous="#s-cal" next="#s-cal" other="#s-cal" />
          <Calendar
            view="month"
            period="Déc. 2026"
            weeks={[week(0), week(7), week(14), week(21), week(28)]}
            previous="#s-cal"
            next="#s-cal"
            other="#s-cal"
          />
          <CalendarKey />
        </>
      ),
    },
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

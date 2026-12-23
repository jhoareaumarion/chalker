import { renderToStaticMarkup } from "react-dom/server";
import { expect, it } from "vitest";
import { Alert } from "../../src/components/Alert";
import { MaxTag } from "../../src/components/MaxTag";
import { ProgressBar } from "../../src/components/ProgressBar";
import { SkillBadge } from "../../src/components/SkillBadge";

it("says in a word where a load comes from", () => {
  const words = (["pr", "estimate", "start"] as const).map(
    (from) => /visually-hidden">([^<]+)</.exec(renderToStaticMarkup(<MaxTag from={from} load="60 kg" />))?.[1],
  );

  expect(words).toEqual(["PR ", "Estimé ", "Départ "]);
});

it("is announced only when the screen asks for it", () => {
  expect(renderToStaticMarkup(<Alert>{"Une note"}</Alert>)).not.toContain("role=");
  expect(renderToStaticMarkup(<Alert role="alert">{"Refusé"}</Alert>)).toContain('role="alert"');
});

it("gives a progress its name and its value", () => {
  expect(renderToStaticMarkup(<ProgressBar value={2} max={6} name="2 skills sur 6" />)).toBe(
    '<progress class="progress-bar" value="2" max="6" aria-label="2 skills sur 6"></progress>',
  );
});

it("shows the best set of a skill that is started, an icon otherwise", () => {
  expect(renderToStaticMarkup(<SkillBadge state="progress" level="5" />)).toContain(">5<");
  expect(renderToStaticMarkup(<SkillBadge state="locked" />)).toContain("#i-lock");
});

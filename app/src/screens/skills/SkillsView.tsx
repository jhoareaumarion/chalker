import type { MouseEvent } from "react";
import { ChipLinks } from "../../components/ChipLinks";
import { Icon } from "../../components/Icon";
import { IconLink } from "../../components/IconLink";
import { LinkButton } from "../../components/LinkButton";
import { SkillLegend } from "../../components/SkillLegend";
import { SkillsetPicker } from "../../components/SkillsetPicker";
import type { Skillset } from "../../components/skillset";
import { TitleRow } from "../../components/TitleRow";
import type { SkillCatalogue } from "../../rules/skill-catalogue";
import type { SkillProgress } from "../../rules/skill-progress";
import { skillTreeCounts, skillTreeMarkupAll, skillTreeMarkupSkillset } from "../../rules/skill-tree-markup";
import { common, skillsetName } from "../../texts/texts";
import { proposalTexts } from "../entry/proposal";
import { RENFO_CHOICE } from "../plan/addresses";
import { SkillTree } from "./SkillTree";
import { skillPageTexts as texts } from "./texts";

export interface SkillsViewProps {
  catalogue: SkillCatalogue;
  progress: SkillProgress;
  /** A skillset of the catalogue, or "all" for the drawing of all of them. */
  skillset: string;
}

/** Tree.cshtml: the tab « Skills », one skillset at a time or all of them for a wide screen. */
export function SkillsView({ catalogue, progress, skillset }: SkillsViewProps) {
  return (
    <div className="stack">
      <TitleRow
        actions={
          <>
            <IconLink href="#/skills/order" icon="i-sort" name={texts("Order.Button")} />
            <LinkButton small href={`#${RENFO_CHOICE}`} icon="i-plus">
              {proposalTexts("Renfo.Button")}
            </LinkButton>
          </>
        }
      >
        <h1>{common("Nav.Skills")}</h1>
      </TitleRow>
      {skillset === "all" ? (
        <All catalogue={catalogue} progress={progress} />
      ) : (
        <One catalogue={catalogue} progress={progress} skillset={skillset} />
      )}
      <p className="muted small">
        {texts("Tree.Goals")} {texts("Tree.Lines")}
      </p>
      <p>
        <a className="text-link" href="#/skills/evidence">
          {texts("Evidence.Link")} <Icon name="i-chevron" small />
        </a>
      </p>
      {skillset !== "all" && (
        <p className="wide-only">
          <a className="text-link" href="#/skills/tree/all">
            {texts("Tree.ShowAll")}
          </a>
        </p>
      )}
    </div>
  );
}

function One({ catalogue, progress, skillset }: SkillsViewProps) {
  return (
    <>
      <SkillsetPicker
        current={skillset as Skillset}
        skillsets={skillTreeCounts(catalogue, progress).map(({ key, ...counts }) => ({
          skillset: key as Skillset,
          name: skillsetName(key),
          href: `#/skills/tree/${key}`,
          ...counts,
        }))}
      />
      <div className="tree-fit">
        <SkillTree drawing={skillTreeMarkupSkillset(catalogue, progress, skillset, texts)} />
      </div>
      <SkillLegend />
    </>
  );
}

/** A link to a skillset scrolls to its column: the address of the app does not change. */
function jump(event: MouseEvent<HTMLDivElement>) {
  const link = event.target instanceof Element && event.target.closest('a[href^="#fam-"]');
  if (!link) return;
  event.preventDefault();
  const key = link.getAttribute("href")?.slice("#fam-".length);
  event.currentTarget.querySelector(`[data-skillset="${key}"]`)?.scrollIntoView({ block: "nearest", inline: "start" });
}

function All({ catalogue, progress }: Omit<SkillsViewProps, "skillset">) {
  return (
    // biome-ignore lint/a11y/noStaticElementInteractions: the links inside are what is focused and pressed.
    // biome-ignore lint/a11y/useKeyWithClickEvents: a link pressed with the keyboard sends a click.
    <div className="stack" onClick={jump}>
      <ChipLinks
        name={texts("Tree.Jump")}
        links={catalogue.skillsets.map(({ key }) => ({
          href: `#fam-${key}`,
          text: skillsetName(key),
          skillset: key as Skillset,
        }))}
      />
      {/* biome-ignore lint/a11y/noNoninteractiveTabindex: a region that scrolls is reached with the keyboard. */}
      <section className="tree-scroll" aria-label={texts("Tree.Title")} tabIndex={0}>
        <SkillTree drawing={skillTreeMarkupAll(catalogue, progress, texts)} />
      </section>
      <SkillLegend />
    </div>
  );
}

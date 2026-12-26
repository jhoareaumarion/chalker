import { useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { useData } from "../../data/useData";
import {
  texts as copyTexts,
  differencePoints,
  differenceText,
  differenceTitle,
  figureLines,
} from "../../site-copy/words";
import type { CopyDifference, SiteSwitch } from "../../storage/tables";
import type { Comparison } from "../../switch/compare";
import { againText, goesText, hereText, leftText, sinceText, texts, thereText } from "../../switch/words";
import { DifferenceCards, LastSession, partTextOfTheApp, readLastSession, Screen } from "../import/CopyScreens";
import { Facts } from "../import/Facts";
import { Actions, Titled } from "./parts";

/** The copy matches, or this logbook has all of it (3). */
export function Copied({ row, onAgain, onContinue }: { row: SiteSwitch; onAgain: () => void; onContinue: () => void }) {
  const last = useData(readLastSession);
  const fromSite = row.kept === "site";
  return (
    <Screen title={fromSite ? copyTexts("Copied") : texts("Checked")}>
      <Alert kind="success" role="status" title={fromSite ? copyTexts("Copied.Same") : texts("Checked.Same")}>
        <p>{fromSite ? copyTexts("Copied.Same.Note") : texts("Checked.Same.Note")}</p>
      </Alert>
      {fromSite && (
        <Card gap="sm">
          <Facts items={figureLines(row.figures, ["sessions", "records", "prs", "skills"])} />
        </Card>
      )}
      {last && <LastSession line={last} note={texts("Last.Note")} />}
      <ActionBar>
        <Button look="ghost" onClick={onAgain}>
          {texts("CopyAgain")}
        </Button>
        <Button look="primary" onClick={onContinue}>
          {texts("Continue")}
        </Button>
      </ActionBar>
    </Screen>
  );
}

/** No switch until it matches (3b). */
export function Differs(props: { differences: readonly CopyDifference[]; onLater: () => void; onAgain: () => void }) {
  const { differences, onLater, onAgain } = props;
  return (
    <Screen title={differenceTitle(differences)}>
      <Alert kind="warn" role="status" title={differencePoints(differences)}>
        <p>{differenceText(differences)}</p>
      </Alert>
      <DifferenceCards differences={differences} />
      <p>{texts("Differs.Site")}</p>
      <p className="muted">{texts("Differs.Contact")}</p>
      <Actions onLater={onLater}>
        <Button look="primary" onClick={onAgain}>
          {texts("CopyAgain")}
        </Button>
      </Actions>
    </Screen>
  );
}

/** A session is half done: nothing takes the place of its progress. */
export const RunFirst = ({ onLater, onAgain }: { onLater: () => void; onAgain: () => void }) => (
  <Titled title={texts("Title")}>
    <Alert kind="warn" role="status" title={copyTexts("Run")}>
      <p>{texts("Run.Note")}</p>
    </Alert>
    <Actions onLater={onLater}>
      <Button look="primary" onClick={onAgain}>
        {texts("CopyAgain")}
      </Button>
    </Actions>
  </Titled>
);

export interface ChooseProps {
  comparison: Comparison;
  base: string | null;
  onLater: () => void;
  onChoose: (kept: SiteSwitch["kept"]) => void;
}

/** Both sides have something new: the athlete chooses, and reads what each choice leaves out (4). */
export function Choose({ comparison: { here, there }, base, onLater, onChoose }: ChooseProps) {
  const [kept, setKept] = useState<SiteSwitch["kept"]>("phone");
  // Of two logbooks that never met, all of the site would be named: how many are enough.
  const again = base === null ? leftText(there) : againText(there, partTextOfTheApp);
  return (
    <Titled title={texts("Choose")} note={sinceText(base)}>
      <fieldset className="field">
        <legend className="visually-hidden">{texts("Choose.Legend")}</legend>
        <div className="stack-sm">
          <Kept name="phone" kept={kept} onKeep={setKept} says={hereText(here)} loses={again} />
          <Kept name="site" kept={kept} onKeep={setKept} says={thereText(there)} loses={goesText(here)} />
        </div>
      </fieldset>
      <Actions onLater={onLater}>
        <Button look="primary" onClick={() => onChoose(kept)}>
          {texts("Continue")}
        </Button>
      </Actions>
    </Titled>
  );
}

function Kept(props: {
  name: SiteSwitch["kept"];
  kept: SiteSwitch["kept"];
  onKeep: (kept: SiteSwitch["kept"]) => void;
  says: string;
  loses: string;
}) {
  const { name, kept, onKeep, says, loses } = props;
  const id = `keep-${name}`;
  return (
    <Card gap="sm">
      <label className="check">
        <input
          type="radio"
          name="kept"
          checked={kept === name}
          onChange={() => onKeep(name)}
          aria-describedby={`${id}-says ${id}-loses`}
        />{" "}
        <strong>{texts(name === "phone" ? "Choose.Phone" : "Choose.Site")}</strong>
      </label>
      <p id={`${id}-says`}>{says}</p>
      <p id={`${id}-loses`} className="muted small">
        {loses}
      </p>
    </Card>
  );
}

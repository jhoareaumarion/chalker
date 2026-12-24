import { useToday } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { Icon } from "../../components/Icon";
import { MaxTag } from "../../components/MaxTag";
import { useData } from "../../data/useData";
import { BACK, open } from "../../navigation";
import { page } from "../../page";
import { frenchDay, frenchNumber } from "../../rules/french";
import type { LiftNote, LiftTile } from "../../rules/pr-renfo";
import { RENFO_PLANNER_MAX_LIFTS } from "../../rules/renfo-planner-rules";
import { LIFTS_CHOICE, liftsProposalAddress } from "./addresses";
import { LiftPicker, type PickerTile } from "./LiftPicker";
import { pickerTexts as texts } from "./liftWords";
import { readRenfoChoices } from "./readers";

interface Tile extends PickerTile {
  readonly of: LiftTile;
}

/** The sign of a 1RM and its load: « 105 kg », or « 3RM 95 kg ». */
function Sign({ note: { sign, loadKg, reps } }: { note: LiftNote }) {
  const load = frenchNumber(loadKg, "0.##");
  return (
    <MaxTag
      from={sign}
      load={reps === 1 ? texts("Renfo.Tag.Kg", load) : texts("Session.Tile.PrReps", load, String(reps))}
    />
  );
}

function maxLine({ line }: LiftTile) {
  const load = frenchNumber(line.loadKg, "0.##");
  const share = String(line.sharePercent);
  if (line.from === "start") return texts("Renfo.Max.Start", load, share);
  if (line.from === "lift") return texts("Renfo.Max.Lift", load, line.lift, share);
  if (line.from === "record") return texts("Renfo.Max", load, frenchDay(line.performedOn, "d MMM yyyy"), share);
  return texts("Renfo.Max.Own", load, String(line.reps), share);
}

function Legend() {
  return (
    <ul className="lc-legend">
      <li>
        <span className="tag tag-pr">
          <Icon name="i-star" small />
        </span>
        {texts("Renfo.Legend.Pr")}
      </li>
      <li>
        <span className="tag" aria-hidden="true">
          {"≈"}
        </span>
        {texts("Renfo.Legend.Estimate")}
      </li>
      <li>
        <span className="tag tag-start">
          <Icon name="i-sprout" small />
        </span>
        {texts("Renfo.Legend.Start")}
      </li>
    </ul>
  );
}

/** Prs/Renfo.cshtml: the lifts of a Renfo that raises their PR. */
function RenfoLifts() {
  const families = useData(readRenfoChoices, useToday());
  if (!families) return <BackTitle href={BACK} title={texts("Renfo.Lifts.Title")} />;
  const tiles = families.map(({ family, tiles }) => ({
    family,
    tiles: tiles.map(
      (of): Tile => ({
        of,
        id: of.movement.id,
        name: of.movement.name,
        keywords: `${of.seed.name} ${of.seed.family ?? ""} ${
          of.seed.pattern ? texts(`Session.Keywords.${of.seed.pattern}` as "Session.Keywords.squat") : ""
        }`,
        note: <Sign note={of.note} />,
        interferences: of.interferences,
      }),
    ),
  }));
  const most = String(RENFO_PLANNER_MAX_LIFTS);
  return (
    <LiftPicker
      eyebrow={texts("Renfo.Step")}
      title={texts("Renfo.Lifts.Title")}
      hint={texts("Renfo.Lifts.Hint", most)}
      refused={texts("Renfo.Error", most)}
      most={RENFO_PLANNER_MAX_LIFTS}
      families={tiles}
      initial={[]}
      legend={<Legend />}
      chosenTitle={texts("Renfo.Chosen")}
      head={(tile) => (
        <p className="lift-max">
          <Sign note={tile.of.note} />
        </p>
      )}
      card={({ of }) => (
        <>
          <p className="muted small">{maxLine(of)}</p>
          {of.seed.techniqueLimited && <p className="hint">{texts("Renfo.Technique")}</p>}
        </>
      )}
      submit={texts("Renfo.Submit")}
      onSubmit={(ids) => open(liftsProposalAddress(ids))}
    />
  );
}

export default page(LIFTS_CHOICE, RenfoLifts);

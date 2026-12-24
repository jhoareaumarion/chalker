import type { ReactNode } from "react";
import { ActionBar } from "../../components/ActionBar";
import { Button } from "../../components/Button";
import { LinkButton } from "../../components/LinkButton";
import { LinkTabs } from "../../components/LinkTabs";
import { List } from "../../components/List";
import { MuscleCard } from "../../components/MuscleCard";
import type { MuscleIntensities } from "../../components/MuscleMap";
import { PrTryCard } from "../../components/PrTryCard";
import { RecordRow } from "../../components/RecordRow";
import { TextLink } from "../../components/TextLink";
import type { LiftHistoryRow } from "../../rules/lift-history";
import type { LiftPage } from "../../rules/lift-page";
import type { MuscleLevels } from "../../rules/movement-catalogue";
import { muscleCardOf } from "../../rules/muscle-card";
import { PRS_TO_ATTEMPT_WOD_MAX_REPS, type PrToAttempt } from "../../rules/prs-to-attempt";
import { REP_MAX_RECORD_REP_CHOICES } from "../../rules/rep-max-record";
import musclesFr from "../../texts/muscles.fr.json";
import { reader } from "../../texts/texts";
import { prChoiceAddress } from "../plan/addresses";
import { recordTexts } from "./recordTexts";
import { WeightCard } from "./WeightCard";
import { amount, load, partName, ratioText, repsName, shortDay, sourceDay, texts, weight } from "./words";

// The page of a lift (Lifts/Lift.cshtml).

const muscleText = reader(musclesFr);

interface Ignore {
  onIgnore?: ((reps: number) => void) | undefined;
  busy?: boolean | undefined;
}

function Muscles({ muscles }: { muscles: MuscleLevels }) {
  const card = muscleCardOf(muscles, "Muscles", (key) => muscleText(key as keyof typeof musclesFr));
  return (
    <MuscleCard title={muscleText("Muscles.Title")} muscles={card.muscles as MuscleIntensities} levels={card.levels}>
      {muscleText("Muscles.Source")}
    </MuscleCard>
  );
}

function Attempt({ liftId, reps, estimateKg, source, onIgnore, busy }: PrToAttempt & Ignore & { liftId: string }) {
  const wod = source.part === "amrap" || source.part === "forTime" || source.part === "emom";
  const day = sourceDay(source.on);
  // The abbreviated month may end with a dot: one full stop, not two.
  const stop = day.endsWith(".") ? "" : ".";
  return (
    <PrTryCard
      estimate={`${amount(estimateKg)}\u00a0${texts("Unit.Kg")}`}
      possible={texts("Try.Possible", String(reps))}
      actions={
        <>
          <LinkButton small icon="i-trophy" href={`#${prChoiceAddress(liftId, reps)}`}>
            {texts("Try.Plan")}
          </LinkButton>
          {onIgnore && (
            <Button small look="ghost" disabled={busy} onClick={() => onIgnore(reps)}>
              {recordTexts("Try.Ignore")}
            </Button>
          )}
        </>
      }
    >
      {texts("Try.From", String(source.reps), amount(source.loadKg))}{" "}
      <a href={`#/sessions/${source.sessionId}`}>{`${partName(source.part)} ${texts("Try.Date.Of", day)}`}</a>
      {wod ? `, ${texts("Try.Capped", String(PRS_TO_ATTEMPT_WOD_MAX_REPS))}` : stop} {texts("Try.Estimate")}
    </PrTryCard>
  );
}

function Record({ record, isCurrentPr, isPastPr, gain, weightKg, ratio, isBestRatio }: LiftHistoryRow) {
  return (
    <RecordRow
      action={
        <TextLink
          href={`#/prs/${record.id}/edit`}
          icon="i-edit"
          name={recordTexts("Edit.Link.Label", shortDay(record.performedOn), load(record.loadKg))}
        >
          {recordTexts("Edit.Link")}
        </TextLink>
      }
      load={load(record.loadKg)}
      {...(isCurrentPr ? { record: "current" } : isPastPr && { record: "past" })}
      {...(gain && { gain: texts("Gain", amount(gain)) })}
      {...(isBestRatio && { tag: texts("Tag.BestRatio") })}
      date={shortDay(record.performedOn)}
      {...(ratio &&
        weightKg && { ratio: { value: ratioText(ratio), weight: texts("Ratio.Weight", weight(weightKg)) } })}
      note={
        <>
          {record.note}
          {record.sessionId && (
            <>
              {" "}
              <a className="text-link" href={`#/sessions/${record.sessionId}`}>
                {texts("History.Session")}
              </a>
            </>
          )}
        </>
      }
    />
  );
}

/** « 1 janv. 2026, 3 févr. 2026 et 4 mars 2026 ». */
const listed = (days: readonly string[]) =>
  days.length < 2 ? days.join("") : `${days.slice(0, -1).join(", ")}${texts("Weight.Chart.And")}${days.at(-1)}`;

function weightNote(withoutWeight: LiftPage["withoutWeight"]) {
  const [first] = withoutWeight;
  if (first === undefined) return texts("Weight.Chart.Note");
  const missing =
    withoutWeight.length === 1
      ? texts("Weight.Chart.Missing.One", shortDay(first))
      : texts("Weight.Chart.Missing.Many", listed(withoutWeight.map(shortDay)));
  return `${texts("Weight.Chart.Note")} ${missing}`;
}

export interface LiftViewProps extends Ignore {
  /** What a record just saved means. */
  notice?: ReactNode;
  page: LiftPage;
  /** Where the tab of a rep count leads. */
  repsHref: (reps: number) => string;
}

export function LiftView({ page, repsHref, notice, onIgnore, busy }: LiftViewProps) {
  const { name, muscles, reps, history, attempt, curve, points, withoutWeight } = page;
  const current = history[0]?.record;
  const best = history.find((row) => row.isBestRatio);
  return (
    <div className="stack">
      <TextLink href="#/prs" icon="i-back">
        {texts("Lift.Back")}
      </TextLink>
      <h1>{name}</h1>
      {notice}
      {muscles && <Muscles muscles={muscles} />}
      <LinkTabs
        name={texts("History.Tabs")}
        tabs={REP_MAX_RECORD_REP_CHOICES.map((n) => ({ href: repsHref(n), text: repsName(n), current: n === reps }))}
      />
      {!current ? (
        <p className="muted">{texts("History.Empty", repsName(reps))}</p>
      ) : (
        <>
          <p>
            <span className="muted">{texts("History.Current")}</span>{" "}
            <strong className="num">
              {texts("History.CurrentValue", load(current.loadKg), shortDay(current.performedOn))}
            </strong>
          </p>
          {best?.ratio && (
            <p>
              <span className="muted">{texts("BestRatio")}</span>{" "}
              <strong className="num">{ratioText(best.ratio)}</strong>
              {", "}
              <span className="num">
                {texts("BestRatio.Record", load(best.record.loadKg), shortDay(best.record.performedOn))}
              </span>
            </p>
          )}
          {attempt && <Attempt {...attempt} liftId={page.liftId} onIgnore={onIgnore} busy={busy} />}
          <p className="muted small">
            {texts("History.Legend")}
            {history.some((row) => row.ratio) && ` ${texts("History.Legend.Weight")}`}
          </p>
          <List>
            {history.map((row) => (
              <Record key={row.record.id} {...row} />
            ))}
          </List>
          <WeightCard
            curve={curve}
            points={points.map(({ day, kg, loadKg }) => ({
              day,
              kg,
              title: texts("Weight.Chart.Point", amount(loadKg), shortDay(day)),
            }))}
            description="Weight.Chart.Description"
            note={weightNote(withoutWeight)}
          />
        </>
      )}
      <ActionBar>
        <LinkButton look="primary" icon="i-plus" href={`#/prs/new/${page.liftId}`}>
          {recordTexts("Lift.Record")}
        </LinkButton>
      </ActionBar>
    </div>
  );
}

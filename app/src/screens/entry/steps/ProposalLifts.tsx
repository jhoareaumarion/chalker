import { type ReactNode, useState } from "react";
import { catalogues } from "../../../catalogues";
import { Alert } from "../../../components/Alert";
import { ConfirmDialog } from "../../../components/ConfirmDialog";
import { Icon } from "../../../components/Icon";
import { LiftPictogram } from "../../../components/LiftPictogram";
import { LoadChart } from "../../../components/LoadChart";
import { MaxTag } from "../../../components/MaxTag";
import { MovementTile } from "../../../components/MovementTile";
import { TileRow } from "../../../components/TileRow";
import { readPlan } from "../../../data/plan";
import { allMovements, allRecords, theAthlete } from "../../../data/shared";
import { useData } from "../../../data/useData";
import { openInPlace, places } from "../../../navigation";
import type { Day } from "../../../rules/days";
import type { Decimal } from "../../../rules/decimal";
import { frenchDay, frenchNumber } from "../../../rules/french";
import { LIFT_ESTIMATES_BAR } from "../../../rules/lift-estimates-rules";
import { liftInterferenceBetween } from "../../../rules/lift-interference";
import { liftStartMaxIsRecord } from "../../../rules/lift-start";
import { type Plan, type PlanLift, planLiftChanged, planLiftsAdvice } from "../../../rules/plan-proposal";
import { planStepsLiftSets, planStepsPrLength } from "../../../rules/plan-steps";
import {
  type PrPick,
  type PrPlan,
  prPlanLiftChanged,
  prPlanOf,
  prPlanTilesOf,
  prPlanTilesOfRenfo,
  type SetTile,
} from "../../../rules/pr-plan";
import { prRenfoSharePercent, prRenfoSign } from "../../../rules/pr-session";
import type { StepsPart } from "../../../rules/session-steps";
import { setEffortViewRounded } from "../../../rules/set-effort-view";
import type { StepsProposal } from "../../../rules/steps-flow";
import { weightBesideLoad } from "../../../rules/weight-beside";
import { type WeightSincePr, weightSincePrOf } from "../../../rules/weight-since-pr";
import type { Database } from "../../../storage/database";
import { newId } from "../../../storage/ids";
import { bodyWeights } from "../../../storage/tables";
import { trainingTexts } from "../../../texts/texts";
import { correctTexts } from "../../correct/words";
import { liftsProposalAddress, picksOf, picksText } from "../../plan/addresses";
import { interferenceReason, liftTexts as texts } from "../../plan/liftWords";
import { useAction } from "../../prs/useAction";
import { useStep } from "../step";

// The lifts of a proposed session on its summary (Sessions/_LiftCard.cshtml, _PlanLiftCard.cshtml, _PrPairs.cshtml,
// _PlanAdvice.cshtml): what steps-edit.js of the site asks its server for, worked out on the phone.

interface PrRead {
  readonly kind: "pr";
  readonly plan: PrPlan;
  readonly weights: ReadonlyMap<string, WeightSincePr>;
}

interface RenfoRead {
  readonly kind: "renfo";
  readonly plan: Plan;
}

async function readLifts(
  data: Database,
  picks: readonly string[],
  lifts: readonly string[],
  day: Day | null,
): Promise<PrRead | RenfoRead | null> {
  if (day === null || picks.length + lifts.length === 0) return null;
  if (lifts.length > 0) {
    const plan = await readPlan(data, { skills: [], types: {}, lifts, area: null }, day);
    return plan && { kind: "renfo", plan };
  }
  const records = await allRecords(data);
  const plan = prPlanOf(
    { catalogue: catalogues.movements, movements: [...(await allMovements(data)).values()], records, today: day },
    picksOf(picks),
    newId,
  );
  if (!plan) return null;
  const athlete = await theAthlete(data);
  const ofDay = weightBesideLoad(await data.all(bodyWeights), athlete.showsWeightWithPrs);
  const weights = plan.picks.flatMap(({ lift, reps, attempt }) => {
    if (!ofDay || !attempt.pr) return [];
    const since = weightSincePrOf(
      ofDay,
      attempt.pr,
      records.filter((r) => r.movementId === lift.id && r.reps === reps),
      day,
    );
    return since ? [[lift.id, since] as const] : [];
  });
  return { kind: "pr", plan, weights: new Map(weights) };
}

/** The card of a lift in place of the tiles of its part, with the title of the card. */
export interface LiftCard {
  readonly title: string;
  readonly content: ReactNode;
}

const NONE: readonly string[] = [];

export interface ProposalLifts {
  /** Above the date: how long, and what to know of these lifts. Null to show what every proposal shows. */
  readonly basis: ReactNode;
  /** Under the estimate of a Renfo for lifts. */
  readonly advice: ReactNode;
  /** Undefined for a part that is not one of a proposed lift. */
  readonly card: (part: StepsPart) => LiftCard | undefined;
}

export function useProposalLifts(proposal: StepsProposal | null, parts: readonly StepsPart[]): ProposalLifts {
  const read = useData(
    readLifts,
    proposal?.picks ? picksText(proposal.picks) : NONE,
    proposal?.lifts ?? NONE,
    proposal?.day ?? null,
  );
  const card = (part: StepsPart): LiftCard | undefined => {
    const sets = read && planStepsLiftSets(part);
    if (!sets) return undefined;
    if (read.kind === "pr") {
      const pick = prPlanLiftChanged(read.plan.picks, sets, true);
      return pick
        ? {
            title: texts("Plan.Pr.Lift.Eyebrow", part.duration, String(pick.reps)),
            content: <PrLift pick={pick} weight={read.weights.get(pick.lift.id)} />,
          }
        : undefined;
    }
    const pick = planLiftChanged(read.plan, sets);
    return pick
      ? { title: texts("Plan.Lifts.Eyebrow", part.duration), content: <RenfoLift pick={pick} changed={pick.changed} /> }
      : undefined;
  };
  return {
    basis: proposal?.picks ? <PrBasis plan={read?.kind === "pr" ? read.plan : null} parts={parts} /> : null,
    advice: read?.kind === "renfo" ? <RenfoAdvice plan={read.plan} parts={parts} /> : null,
    card,
  };
}

const kg = (load: Decimal) => frenchNumber(load, "0.##");
const day = (of: Day) => frenchDay(of, "d MMM yyyy");

const rest = (seconds: number) =>
  seconds % 60 === 0
    ? texts("Plan.Rest.Min", String(seconds / 60))
    : seconds < 60
      ? texts("Plan.Rest.Sec", String(seconds))
      : texts("Plan.Rest.MinSec", String(Math.trunc(seconds / 60)), String(seconds % 60));

const ZONES = { inReserve: "reserve", nearMax: "near", beyondMax: "beyond" } as const;
const TAGS = { warmup: "Plan.Tag.Warmup", target: "Plan.Tag.Target", extra: "Plan.Tag.Extra" } as const;

/** The sets of a lift and the rests between them, as tiles. */
function SetTiles({ lift, tiles }: { lift: string; tiles: readonly SetTile[] }) {
  return (
    <TileRow>
      {tiles.map((tile, i) => {
        if (tile.kind === "rest") {
          return (
            // biome-ignore lint/suspicious/noArrayIndexKey: a tile is its place.
            <MovementTile key={i} movement="Rest" name={texts("Plan.Rest")} scheme={rest(tile.restSeconds)} />
          );
        }
        const { effort, kind } = tile;
        return (
          <MovementTile
            // biome-ignore lint/suspicious/noArrayIndexKey: a tile is its place.
            key={i}
            movement={lift}
            picture={<LiftPictogram lift={lift} />}
            scheme={`${tile.reps} × ${kg(tile.loadKg)} kg`}
            {...(effort && {
              effort: {
                effort: ZONES[effort.zone],
                percent: effort.percent,
                name: texts(
                  `Effort.${effort.basis}`,
                  String(effort.percent),
                  trainingTexts(`Effort.${ZONES[effort.zone]}`),
                ),
              },
            })}
            {...((kind === "warmup" || kind === "target" || kind === "extra") && {
              tag: <span className={kind === "target" ? "tag tag-pr" : "tag"}>{texts(TAGS[kind])}</span>,
            })}
          />
        );
      })}
    </TileRow>
  );
}

function PrLift({ pick, weight }: { pick: PrPick; weight: WeightSincePr | undefined }) {
  const { lift, seed, reps, attempt } = pick;
  const { basis, pr, referenceKg, targetKg, estimate } = attempt;
  const drop = attempt.drop;
  const first = basis === "firstPr";
  const gain = targetKg && referenceKg ? targetKg.minus(referenceKg) : null;
  const step = (key: "Bar" | "Rest" | "Stop") =>
    texts(
      drop ? `Plan.First.Step.${key}.Drop` : `Plan.First.Step.${key}`,
      ...(key === "Bar" ? [kg(LIFT_ESTIMATES_BAR)] : []),
    );
  return (
    <div className="stack-sm">
      <div className="lift-head">
        <LiftPictogram lift={lift.name} />
        <h3 className="item-title">{lift.name}</h3>
        <p className="lift-max">
          {basis === "record" && referenceKg ? (
            texts("Session.Tile.Pr", kg(referenceKg))
          ) : basis === "estimate" && referenceKg ? (
            <>
              {texts("Plan.Estimate.Load", kg(referenceKg))} <span className="tag">{texts("Plan.Tag.Estimation")}</span>
            </>
          ) : (
            <span className="tag">{texts("Plan.Tag.First")}</span>
          )}
        </p>
      </div>
      {weight && pr && (
        <>
          <p className="small weight-context">
            <Icon name="i-info" small />
            <span>
              {texts(
                "Plan.Weight.Changed",
                kg(pr.loadKg),
                day(pr.performedOn),
                frenchNumber(weight.prKg, "0.0"),
                frenchNumber(weight.todayKg, "0.0"),
              )}
            </span>
          </p>
          <p className="small weight-context">
            <span>
              {texts(
                "Plan.Weight.BestRatio",
                frenchNumber(weight.bestRatio, "0.00"),
                frenchDay(weight.best.performedOn, "MMMM yyyy"),
                kg(weight.bestAtTodayKg),
              )}
            </span>
          </p>
        </>
      )}
      {basis === "record" && referenceKg && !targetKg ? (
        <p>
          <strong>{texts("Plan.Pr.NoTarget")}</strong>{" "}
          <span className="muted">{texts("Plan.Pr.NoTarget.Hint", kg(referenceKg))}</span>
        </p>
      ) : basis === "record" && targetKg && gain ? (
        <p>
          <strong>{texts("Plan.Pr.Target", kg(targetKg))}</strong>{" "}
          <span className="delta-up num">
            <svg className="delta-mark" viewBox="0 0 10 10" aria-hidden="true" focusable="false">
              <path d="M5 1L9.5 9H0.5Z" />
            </svg>
            {texts("Plan.Pr.Gain", kg(gain))}
          </span>
        </p>
      ) : estimate && basis === "estimate" ? (
        <p className="muted">
          {estimate.fromAnotherLift
            ? texts("Plan.Estimate.Lift", String(reps), estimate.from.name)
            : texts("Plan.Estimate.Own", String(reps), String(estimate.fromReps))}
        </p>
      ) : (
        <p className="muted">{texts(drop ? "Plan.First.Intro.Drop" : "Plan.First.Intro", String(reps))}</p>
      )}
      <LoadChart attempt={attempt} lift={lift.name} />
      <p className="muted small">
        {texts(
          basis === "record" ? "Plan.Note.Record" : basis === "estimate" ? "Plan.Note.Estimate" : "Plan.Note.First",
          String(reps),
        )}
      </p>
      {first && (
        <ol className="stack-sm">
          <li>{step("Bar")}</li>
          <li>
            {texts(
              drop
                ? "Plan.First.Step.Singles"
                : seed.family === "squat" || seed.family === "deadlift"
                  ? "Plan.First.Step.Lower"
                  : "Plan.First.Step.Upper",
            )}
          </li>
          <li>{step("Rest")}</li>
          <li>
            <strong>{step("Stop")}</strong>
          </li>
        </ol>
      )}
      <details>
        <summary>{texts("Plan.Sets", String(prPlanTilesOf(pick).filter((t) => t.kind !== "rest").length))}</summary>
        <SetTiles lift={lift.name} tiles={prPlanTilesOf(pick)} />
      </details>
      {!first && <p className="muted small">{texts("Plan.Failed")}</p>}
    </div>
  );
}

function RenfoLift({ pick, changed }: { pick: PlanLift; changed: boolean }) {
  const { lift, max, part, attempt } = pick;
  const { prescription } = part;
  const working = part.sets.filter((s) => !s.isWarmup);
  const [first] = working;
  const basis = attempt.basis;
  const share = String(prRenfoSharePercent(pick.seed));
  const same = working.every((s) => s.reps === first?.reps && first && s.loadKg.equals(first.loadKg));
  const heaviest = working.reduce(
    (most, s) => (s.loadKg.greaterThan(most) ? s.loadKg : most),
    first?.loadKg ?? max.loadKg,
  );
  const pause = rest(prescription.restSeconds);
  return (
    <div className="stack-sm">
      <div className="lift-head">
        <LiftPictogram lift={lift.name} />
        <h3 className="item-title">{lift.name}</h3>
        <p className="lift-max">
          <MaxTag from={prRenfoSign(max).sign} load={texts("Renfo.Tag.Kg", kg(setEffortViewRounded(max.loadKg)))} />
        </p>
      </div>
      {max.kind !== "base" && !liftStartMaxIsRecord(max) && (
        <p className="muted small">
          {max.from !== null
            ? texts("Plan.Lifts.From.Lift", max.from)
            : texts("Plan.Lifts.From.Reps", max.own?.source === "fromThreeRepMax" ? "3" : "5")}
        </p>
      )}
      {!changed && first ? (
        <p>
          <strong>
            {texts("Plan.Lifts.Sets", String(prescription.sets), String(prescription.reps), kg(first.loadKg))}
          </strong>{" "}
          <span className="muted">
            {texts(
              basis === "record"
                ? "Plan.Lifts.Dose"
                : basis === "start"
                  ? "Plan.Lifts.Dose.Start"
                  : "Plan.Lifts.Dose.Estimate",
              share,
              String(prescription.minReps),
              String(prescription.maxReps),
              pause,
            )}
          </span>
        </p>
      ) : (
        first && (
          <p>
            <strong>
              {same
                ? texts("Plan.Lifts.Sets", String(working.length), String(first.reps), kg(first.loadKg))
                : texts("Plan.Lifts.Sets.Mixed", String(working.length), kg(heaviest))}
            </strong>{" "}
            <span className="muted">{texts("Plan.Lifts.Rest", pause)}</span>
          </p>
        )
      )}
      {basis === "start" && (
        <Alert role="note" title={texts("Plan.Lifts.Easy.Title")}>
          <p>{texts("Plan.Lifts.Easy")}</p>
        </Alert>
      )}
      <details>
        <summary>{texts("Plan.Lifts.Fold", String(part.sets.length))}</summary>
        <div className="stack-sm">
          <LoadChart attempt={attempt} lift={lift.name} />
          <p className="muted small">{texts("Plan.Lifts.Chart")}</p>
          <SetTiles lift={lift.name} tiles={prPlanTilesOfRenfo(attempt, max)} />
        </div>
      </details>
      <p className="muted small">
        {basis === "start" ? texts("Plan.Lifts.Next.Start", lift.name) : texts("Plan.Lifts.Next")}
      </p>
    </div>
  );
}

const liftsIn = (parts: readonly StepsPart[]) =>
  new Set(parts.flatMap((p) => (p.type === "strength" ? p.blocks.flatMap((b) => b.lift?.id ?? []) : [])));

/** How long the PR session is as it stands, and which of its lifts interfere. */
function PrBasis({ plan, parts }: { plan: PrPlan | null; parts: readonly StepsPart[] }) {
  const length = planStepsPrLength(parts);
  const lifts = liftsIn(parts);
  const pairs = plan?.pairs.filter(({ first, second }) => lifts.has(first.lift.id) && lifts.has(second.lift.id)) ?? [];
  return (
    <>
      {length && (
        <p>
          <strong>
            {length.lifts === 1
              ? texts("Plan.Pr.Summary.One", String(length.minutes))
              : texts("Plan.Pr.Summary", String(length.lifts), String(length.minutes))}
          </strong>
        </p>
      )}
      <p className="hint">{texts("Plan.Pr.Hint")}</p>
      {pairs.length > 0 && (
        <Alert kind="warn" role="status" title={texts("Plan.Pr.Warn.Title")}>
          {pairs.map(({ first, second, interference }) => (
            <p key={`${first.lift.id}:${second.lift.id}`}>
              <strong>{texts("Plan.Pr.Warn.Pair", first.lift.name, second.lift.name)}</strong>
              {texts("Plan.Pr.Warn.Reason", interferenceReason(interference))}{" "}
              {texts(interference.level === "strong" ? "Plan.Pr.Warn.Advice.Strong" : "Plan.Pr.Warn.Advice.Moderate")}
            </p>
          ))}
        </Alert>
      )}
    </>
  );
}

const ADVICE = {
  upper: "Plan.Lifts.Warn.Advice.Upper",
  lower: "Plan.Lifts.Warn.Advice.Lower",
} as const;

/** What to know of the lifts of a Renfo: the second interferes with the first, or a lift is mostly technique. */
function RenfoAdvice({ plan, parts }: { plan: Plan; parts: readonly StepsPart[] }) {
  const [first, second] = plan.lifts;
  const lifts = liftsIn(parts);
  const both = first && second && lifts.has(first.lift.id) && lifts.has(second.lift.id);
  const interference = both ? liftInterferenceBetween(first.seed, second.seed) : null;
  const advice = both ? planLiftsAdvice(first.seed, second.seed) : null;
  return (
    <>
      {both && interference && (
        <Alert kind="warn" role="status" title={texts("Plan.Pr.Warn.Title")}>
          <p>
            <strong>{texts("Plan.Pr.Warn.Pair", first.lift.name, second.lift.name)}</strong>
            {texts("Plan.Pr.Warn.Reason", interferenceReason(interference))}{" "}
            {texts(advice ? ADVICE[advice] : "Plan.Lifts.Warn.Advice", second.lift.name)}
          </p>
          <p>
            <KeepFirst id={first.lift.id} name={first.lift.name} />
          </p>
        </Alert>
      )}
      {plan.lifts
        .filter((l) => l.seed.techniqueLimited)
        .map(({ lift }) => (
          <Alert key={lift.id} role="note" title={texts("Plan.Lifts.Technique.Title", lift.name)}>
            <p>{texts("Plan.Lifts.Technique")}</p>
          </Alert>
        ))}
    </>
  );
}

/** The proposal again, with the first lift only; what was changed is asked about first. */
function KeepFirst({ id, name }: { id: string; name: string }) {
  const { proposal: own } = useStep();
  const [asked, setAsked] = useState(false);
  const { busy, run } = useAction();
  const keep = () => {
    const here = places.get().at(-1)?.address;
    openInPlace((address) => address === here, liftsProposalAddress([id]));
  };
  return (
    <>
      <button type="button" className="text-link" onClick={() => (own?.changed ? setAsked(true) : keep())}>
        {texts("Plan.Lifts.Warn.KeepFirst", name)}
      </button>
      <ConfirmDialog
        open={asked}
        onClose={() => setAsked(false)}
        title={correctTexts("Edit.Leave")}
        confirm={{
          text: correctTexts("Edit.Ok"),
          look: "danger-solid",
          busy,
          onClick: () =>
            run(async () => {
              await own?.forget();
              keep();
            }),
        }}
      >
        {null}
      </ConfirmDialog>
    </>
  );
}

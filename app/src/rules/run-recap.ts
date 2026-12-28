import type { Decimal } from "./decimal";
import { FIRST_PR_SEARCH_REPS } from "./first-pr-search";
import type { Movements } from "./movement";
import { partTextScore } from "./part-text";
import { newRunScore, runScoreFields } from "./run-model";
import type { PlayedStep, RunPlan, RunPlanPart } from "./run-plan";
import { type PlayedSet, type RunProgress, runIsDone, runPartEnd, runSets } from "./run-progress";
import { reserveText, runPlanned } from "./run-screen";
import { runLength, runNumber } from "./run-text";
import type { RunWords } from "./run-words";
import { sessionInputScore } from "./session-input";

// assets/run.js, `recap`: the summary at the end of a run, as the tiles of a session.

export interface RecapTag {
  readonly kind: "warmup" | "adjusted" | "failed" | "reserve" | "skipped" | "missing";
  readonly text: string;
}

export interface RecapTile {
  readonly name: string;
  /** What was done, "4 × 12 · 45 kg"; the side then the load on lines of their own. */
  readonly scheme: readonly string[];
  /** « au lieu de Push-up », for a variant. */
  readonly instead: string | null;
  readonly tags: readonly RecapTag[];
}

export interface RecapPart {
  readonly title: string;
  /** The score of a WOD that was done. */
  readonly score: string | null;
  readonly tiles: readonly RecapTile[];
}

/** Each part of a run, done or not. */
export const runRecap = (
  words: RunWords,
  plan: RunPlan,
  progress: RunProgress,
  movements: Movements,
  newId: () => string,
): readonly RecapPart[] =>
  plan.parts.map((part, i) => {
    const { wod, title } = part;
    if (!wod) return { title, score: null, tiles: movementTiles(words, plan, progress, i) };
    const own = progress.parts[i];
    const isDone = own !== undefined && runIsDone(own);
    const isSkipped = own?.steps[0]?.skipped === true;
    // A WOD passed or not reached is said on each tile, as for a movement.
    const tags: RecapTag[] = isSkipped ? [skippedTag(words, 1)] : isDone ? [] : [missingTag(words, 1)];
    return {
      title,
      score: isDone && !isSkipped ? scoreText(words, wod, progress, movements, newId) : null,
      tiles: wod.movements.map(({ name, scheme }) => ({ name, scheme: [scheme], instead: null, tags })),
    };
  });

/** The score as the card of the session will show it; null while it is not valid. */
function scoreText(
  words: RunWords,
  { part }: NonNullable<RunPlanPart["wod"]>,
  { scores }: RunProgress,
  movements: Movements,
  newId: () => string,
): string | null {
  const { scored } = sessionInputScore(part, runScoreFields(scores[part.position] ?? newRunScore()), newId);
  return scored && partTextScore(words, scored, movements);
}

const skippedTag = ({ run }: RunWords, count: number): RecapTag => ({
  kind: "skipped",
  text: count === 1 ? run("Run.Recap.Skipped.One") : run("Run.Recap.Skipped.Other", String(count)),
});

const missingTag = ({ run }: RunWords, count: number): RecapTag => ({
  kind: "missing",
  text: count === 1 ? run("Run.Recap.Missing.One") : run("Run.Recap.Missing.Other", String(count)),
});

/** The sets of a movement, the warm-up apart; or one attempt of a PR session. */
interface Tried {
  readonly step: PlayedStep;
  readonly isAlone: boolean;
  readonly sets: PlayedSet[];
  skipped: number;
  missing: number;
}

function movementTiles(words: RunWords, plan: RunPlan, progress: RunProgress, i: number): readonly RecapTile[] {
  const { run } = words;
  const part = progress.parts[i];
  if (!part) return [];
  const tried: Tried[] = [];
  const together = new Map<string, Tried>();
  for (const [index, set] of runSets(plan, progress, i).entries()) {
    const { step } = set;
    // The sets after a lift that ended early are neither done nor missing.
    if (step.kind === "rest" || index >= runPartEnd(part)) continue;
    const isAlone = step.isAttempt || (plan.parts[i]?.searches === true && !step.isWarmup);
    const key = `${step.name}|${step.isWarmup}`;
    let own = isAlone ? undefined : together.get(key);
    if (!own) {
      own = { step, isAlone, sets: [], skipped: 0, missing: 0 };
      tried.push(own);
      if (!isAlone) together.set(key, own);
    }
    if (index >= part.step) own.missing++;
    else if (set.progress.skipped) own.skipped++;
    else own.sets.push(set);
  }

  return tried.flatMap(({ step, isAlone, sets, skipped, missing }) => {
    const warmup: RecapTag[] = step.isWarmup ? [{ kind: "warmup", text: run("Sets.Warmup") }] : [];
    const tiles = grouped(sets, isAlone).map((group): RecapTile => {
      const [{ name, progress: first }] = group;
      const tags: RecapTag[] = [...warmup];
      if (group.some(isAdjusted)) tags.push({ kind: "adjusted", text: run("Run.Recap.Adjusted") });
      if (first.failed) tags.push({ kind: "failed", text: run("Run.Failed") });
      if (first.reserve !== null && !group.some((set) => set.step.isRated)) {
        tags.push({ kind: "reserve", text: run("Run.Search.Reserve", reserveText(first.reserve)) });
      }
      const instead = name === step.name ? null : run("Run.Scale.Instead", step.name);
      return { name, scheme: schemeOf(words, group), instead, tags };
    });
    const last = tiles.pop() ?? { name: step.name, scheme: ["–"], instead: null, tags: warmup };
    const left = [
      ...(skipped > 0 ? [skippedTag(words, skipped)] : []),
      ...(missing > 0 ? [missingTag(words, missing)] : []),
    ];
    return [...tiles, { ...last, tags: [...last.tags, ...left] }];
  });
}

type Group = readonly [PlayedSet, ...PlayedSet[]];

/** The sets of the same movement in a row; a failed one is alone. */
function grouped(sets: readonly PlayedSet[], isAlone: boolean): readonly Group[] {
  const groups: [PlayedSet, ...PlayedSet[]][] = [];
  for (const set of sets) {
    const last = groups.at(-1);
    const isAlike = last && last[0].name === set.name && !last[0].progress.failed && !set.progress.failed;
    if (isAlike && !isAlone) last.push(set);
    else groups.push([set]);
  }
  return groups;
}

const isAdjusted = ({ step, reps, loadKg, isVariant }: PlayedSet) =>
  (!step.isMax && reps !== step.reps) || (!isVariant && step.loadKg !== null && !loadKg?.equals(step.loadKg));

/** « 4 × 12 · 45 kg », « 3-3-3-2 · 85 kg », « 5 × 50 kg » for one set of 5, « 3 × 45 s · 40 kg » for a hold. */
function schemeOf(words: RunWords, sets: Group): readonly string[] {
  const { run } = words;
  const [first] = sets;
  const { step, side, boxCm } = first;
  const count = sets.length;
  const joined = (said: readonly (string | null)[]) => said.filter((text) => text).join(" · ");
  const spread = <T>(values: readonly T[], compare: (a: T, b: T) => number, show: (value: T) => string) => {
    const sorted = values.toSorted(compare).map(show);
    const [low = "", high = low] = [sorted[0], sorted.at(-1)];
    return low === high ? low : run("Run.Recap.Range", low, high);
  };
  const ofNumbers = (values: readonly number[], show: (value: number) => string) =>
    spread(values, (a, b) => a - b, show);
  const length = (seconds: number) => runLength(words, seconds).replaceAll(" ", "\u00a0");

  const loads = sets.flatMap((set) => (set.isVariant || !set.loadKg ? [] : [set.loadKg]));
  const range = spread(loads, (a, b) => a.compare(b), runNumber);
  const load = loads.length > 0 ? `${step.pair ? "2 × " : ""}${range}\u00a0kg` : null;
  // A loaded hold is told by the seconds it was held.
  const lengths = sets.map((set) => (set.step.maxSeconds && set.progress.heldSeconds) ?? set.step.seconds ?? 0);
  const hasLength = lengths[0] !== undefined && lengths[0] > 0;

  if (first.reps !== null) {
    const reps = sets.map((set) => set.reps ?? 0);
    const isSame = new Set(reps).size === 1;
    const several = isSame
      ? `${count} × ${reps[0]}`
      : count <= 6
        ? reps.join("-")
        : `${count} × ${ofNumbers(reps, String)}`;
    const done = count === 1 ? String(first.reps) : several;
    const seconds = hasLength ? length(lengths[0] ?? 0) : null;
    const max = step.isMax ? run("Run.Max.Done") : null;
    if (side) {
      const sided = words.text(side === "arm" ? "Side.arm" : "Side.leg");
      return [joined([done, seconds, max]), sided, ...(load ? [load] : [])];
    }
    if (count === 1 && load && !seconds) return [joined([`${first.reps} × ${load}`, max])];
    return [joined([done, seconds, boxCm && `${runNumber(boxCm)} cm`, load, max])];
  }

  // A hold or a distance has no reps: its length or its quantity, once a set.
  const each = hasLength ? ofNumbers(lengths, length) : step.kind === "free" ? "" : step.detail;
  return [joined([each && count > 1 ? `${count} × ${each}` : each, load]) || run("Run.DoneOne")];
}

/** The sets said failed, all parts together: « Force A · Back squat : 1 reps · 105 kg ». */
export const runFailedSets = (words: RunWords, plan: RunPlan, progress: RunProgress): readonly string[] =>
  plan.parts.flatMap(({ title }, i) =>
    runSets(plan, progress, i)
      .filter((set, index) => set.progress.failed && index < (progress.parts[i]?.step ?? 0))
      .map((set) => `${title} · ${set.step.name} : ${runPlanned(words, set)}`),
  );

/** What each search of a first max found: its heaviest full set of 3, which becomes a record with the session. */
export const runFound = (
  { run }: RunWords,
  plan: RunPlan,
  progress: RunProgress,
): readonly { readonly loadKg: Decimal | null; readonly text: string }[] =>
  plan.parts.flatMap(({ searches }, i) => {
    if (!searches) return [];
    const reached = progress.parts[i]?.step ?? 0;
    const sets = runSets(plan, progress, i);
    const isFull = ({ step, reps, progress: { skipped, failed } }: PlayedSet, index: number) =>
      step.searchAdds !== null && index < reached && !skipped && !failed && reps === FIRST_PR_SEARCH_REPS;
    const [loadKg = null] = sets
      .filter(isFull)
      .flatMap((set) => set.loadKg ?? [])
      .toSorted((a, b) => b.compare(a));
    const found = loadKg ? run("Run.Search.Found", runNumber(loadKg)) : run("Run.Search.FoundNone");
    return [{ loadKg, text: `${sets.find(({ step }) => step.searchAdds !== null)?.step.name ?? ""} · ${found}` }];
  });

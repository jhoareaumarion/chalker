import { Decimal } from "../rules/decimal";
import type { Rise } from "../rules/heavy-day";
import type { RunAdjustment } from "../rules/run-model";
import type { RunPlan } from "../rules/run-plan";
import { type RunProgress, runRestore } from "../rules/run-progress";
import type { Session } from "../rules/session";
import type { Feeling } from "../storage/tables";

// What the phone keeps of a run, as JSON in a draft (src/data/sessionDrafts.ts).

/** Raise it when the progress changes so that what was kept before cannot be read: such a run begins again. */
const VERSION = 1;

/** A run kept for longer opens on « Ta séance », which offers to go on (#1121). */
const DAY = 86_400_000;

export interface KeptRun {
  readonly version: number;
  /** `updatedAt` of the plan: another one is another run. */
  readonly plannedAt: string;
  /** `runProgressKey`. */
  readonly key: string;
  readonly adjustment: RunAdjustment | null;
  /** The lines a heavy day held; not there in a run that an earlier version kept. */
  readonly held?: readonly Rise[];
  readonly progress: RunProgress;
  readonly rpe: number | null;
  /** Fatigue and soreness; not there in a run that an earlier version kept. */
  readonly feeling?: Feeling | null;
  /** When it was written, in ms. */
  readonly at: number;
}

const LOAD = "kg:";

/** A load is a Decimal, which JSON would write as its parts. */
export const writeRun = (run: Omit<KeptRun, "version">): string =>
  JSON.stringify({ version: VERSION, ...run } satisfies KeptRun, (_, value: unknown) =>
    value instanceof Decimal ? `${LOAD}${value}` : value,
  );

const isAdjustment = (kind: unknown): kind is RunAdjustment =>
  kind === "lighten" || kind === "recover" || kind === "lightenWod";

/** Null when this version of the app cannot read it. */
export function readRun(content: string | null): KeptRun | null {
  if (content === null) return null;
  try {
    const kept = JSON.parse(content, (_, value: unknown) =>
      typeof value === "string" && value.startsWith(LOAD) ? Decimal.of(value.slice(LOAD.length)) : value,
    ) as KeptRun;
    if (kept.version !== VERSION || typeof kept.at !== "number" || !Array.isArray(kept.progress.parts)) return null;
    if (kept.adjustment !== null && !isAdjustment(kept.adjustment)) return null;
    return kept;
  } catch {
    return null;
  }
}

/** The progress that was kept, checked by `draw`, which draws its screen; null when it is another run's, or unreadable. */
export function restoredRun(
  kept: KeptRun,
  key: string,
  plan: RunPlan,
  draw: (progress: RunProgress) => unknown,
): RunProgress | null {
  if (kept.key !== key) return null;
  try {
    const progress = runRestore(plan, kept.progress);
    if (progress.startedAt === null) return null;
    draw(progress);
    draw({ ...progress, screen: "start" });
    return progress;
  } catch {
    return null;
  }
}

/** Begun so long ago that the athlete is asked whether they go on. */
export const isOld = ({ startedAt }: RunProgress, now: number) =>
  startedAt !== null && Math.abs(now - startedAt) >= DAY;

/** Whether the app opens on it: not a run of the day before, nor one whose plan was changed, done or deleted since. */
export const opensOn = ({ progress, plannedAt }: KeptRun, session: Session | null, now: number): boolean =>
  session?.isPlanned === true &&
  session.updatedAt === plannedAt &&
  progress.startedAt !== null &&
  !isOld(progress, now);

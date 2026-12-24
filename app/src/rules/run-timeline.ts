import type { RunPlan } from "./run-plan";
import { type RunProgress, runTick, runTimer } from "./run-progress";

// The app alone (#1122): what a run does by itself, worked out before it happens. A notification plays it with the phone
// locked (src/run/cards.ts), and the app that wakes up late finds where the run is by the same rule. So both agree.

export interface RunSpan {
  /** When it begins, in ms since 1970: when the timer before it ended. */
  readonly at: number;
  readonly progress: RunProgress;
}

/** The run now, then after each timer that ends if nobody touches anything, until something waits for the athlete. */
export function runTimeline(plan: RunPlan, progress: RunProgress, now: number): readonly RunSpan[] {
  const spans: RunSpan[] = [{ at: now, progress }];
  for (let last = progress; ; ) {
    const timer = runTimer(plan, last);
    if (!timer) return spans;
    last = runTick(plan, last, timer.endsAt).progress;
    spans.push({ at: timer.endsAt, progress: last });
  }
}

/** Where a run is that the phone went on with: every timer that ended since led to what follows it, at its instant. */
export const runCatchUp = (plan: RunPlan, progress: RunProgress, now: number): RunProgress =>
  runTimeline(plan, progress, now).findLast(({ at }) => at <= now)?.progress ?? progress;

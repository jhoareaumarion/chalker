import { useSyncExternalStore } from "react";
import type { OpenRun, RunPress, RunState } from "../../run/openRun";

/** What every screen of the run takes. */
export interface RunScreenProps {
  run: OpenRun;
  state: RunState;
  press: (press: RunPress) => void;
  /** Asks before a run that is begun is left. */
  onQuit: () => void;
}

/** What is drawn of the time: `read` gives a text or a number, and the screen is drawn again when it changes. */
export const useTime = <T extends string | number | null>(run: OpenRun, read: () => T): T =>
  useSyncExternalStore(run.ticks.subscribe, read);

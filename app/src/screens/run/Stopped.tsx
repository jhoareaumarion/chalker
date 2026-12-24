import { Alert } from "../../components/Alert";
import type { RunStopped } from "../../rules/run-progress";
import { partTexts } from "../../texts/texts";
import { texts } from "./words";

const TYPES = { amrap: "Type.Amrap", for_time: "Type.ForTime", emom: "Type.Emom" } as const;

/** What went on, or ended, while the app was stopped. */
export function Stopped({ stopped, asksScore = false }: { stopped: RunStopped; asksScore?: boolean }) {
  return (
    <Alert role="status" title={texts("Run.Stopped")}>
      <p>{textOf(stopped, asksScore)}</p>
    </Alert>
  );
}

function textOf(stopped: RunStopped, asksScore: boolean): string {
  if (stopped.name === null) return texts(`Run.Stopped.${stopped.what}`);
  if (stopped.what === "wodGoesOn" || stopped.what === "wodOver") {
    const type = partTexts(TYPES[stopped.name]);
    return texts(
      stopped.what === "wodOver" && asksScore ? "Run.Stopped.wodOver.Score" : `Run.Stopped.${stopped.what}`,
      type,
    );
  }
  return texts(`Run.Stopped.${stopped.what}`, stopped.name);
}

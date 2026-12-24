import { IconButton } from "../../components/IconButton";
import { texts } from "./words";

/** The title of a screen of the run, with the way out: there is no tab. */
export function RunTitle({ children, onQuit }: { children: string; onQuit: () => void }) {
  return (
    <div className="back-title">
      <IconButton icon="i-back" look="ghost" name={texts("Run.Quit")} onClick={onQuit} />
      <h1>{children}</h1>
    </div>
  );
}

import { IconButton } from "../../components/IconButton";
import { texts } from "./words";

/** The title of a screen of the run, with the way out: there is no tab. */
export function RunTitle({
  children,
  onQuit,
  name = texts("Run.Quit"),
}: {
  children: string;
  onQuit: () => void;
  name?: string | undefined;
}) {
  return (
    <div className="back-title">
      <IconButton icon="i-back" look="ghost" name={name} onClick={onQuit} />
      <h1>{children}</h1>
    </div>
  );
}

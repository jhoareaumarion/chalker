import { trainingTexts } from "../texts/texts";
import { Icon } from "./Icon";

/** « Lancer »: runs a planned session that is due. `session` and `day` name it: « Renfo », « mer. 16 déc. ». */
export function RunChip({ href, session, day }: { href: string; session: string; day: string }) {
  const name = trainingTexts("Run.Name", session, day);
  return (
    <a className="run-chip num" href={href} aria-label={name} title={name}>
      <Icon name="i-play" small />
      {trainingTexts("Run")}
    </a>
  );
}

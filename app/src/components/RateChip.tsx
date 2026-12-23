import { trainingTexts } from "../texts/texts";
import { Icon } from "./Icon";

/** « RPE »: rates the effort of a session that has none. `session` and `day` name it: « For Time », « sam. 12 déc. ». */
export function RateChip({ href, session, day }: { href: string; session: string; day: string }) {
  const name = trainingTexts("Rpe.Ask.Name", session, day);
  return (
    <a className="rpe-ask-chip num" href={href} aria-label={name} title={name}>
      <Icon name="i-flame" small />
      {trainingTexts("Rpe.Ask")}
    </a>
  );
}

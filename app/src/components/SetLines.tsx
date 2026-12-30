import { Fragment, type ReactNode } from "react";
import { componentTexts } from "../texts/texts";
import { EffortPill, type EffortPillProps } from "./EffortPill";
import { Tag } from "./Tag";

export interface SetLine {
  id: string;
  /** « 1 × 5 @ 100 kg », and the tag « PR » or « Échec ». */
  text: ReactNode;
  effort?: EffortPillProps;
  /** Under it, the load of each set in order when they differ. */
  loads?: readonly LineLoad[];
}

export interface LineLoad {
  /** « 120 », « 140 kg »; null for one that is not noted. */
  text: string | null;
  isMax: boolean;
  failed: boolean;
}

/** The sets of a lift, one per line. */
export function SetLines({ sets }: { sets: readonly SetLine[] }) {
  return (
    <ol className="sets-view">
      {sets.map(({ id, text, effort, loads }) => (
        <Fragment key={id}>
          {effort ? (
            <li className="set-row">
              <span>{text}</span>
              <EffortPill {...effort} />
            </li>
          ) : (
            <li>{text}</li>
          )}
          {loads && <li className="set-loads">{loads.map(loadOf)}</li>}
        </Fragment>
      ))}
    </ol>
  );
}

const loadOf = ({ text, isMax, failed }: LineLoad, at: number) => (
  <Fragment key={at}>
    {at > 0 && " · "}
    {text === null ? (
      <>
        <span aria-hidden="true">{componentTexts("Loads.Dash")}</span>
        <span className="visually-hidden">{componentTexts("Loads.Unknown")}</span>
      </>
    ) : isMax ? (
      <strong>{text}</strong>
    ) : (
      text
    )}
    {failed && (
      <>
        {" "}
        <Tag>{componentTexts("Loads.Failed")}</Tag>
      </>
    )}
  </Fragment>
);

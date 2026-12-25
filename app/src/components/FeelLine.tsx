import { trainingTexts as texts } from "../texts/texts";
import { Button } from "./Button";

export interface FeelLineProps {
  /** Null without an answer. 0 is one. */
  fatigue: number | null;
  soreness: number | null;
  onEdit: () => void;
}

/** What was answered of the state before a session, on one line, with the way back to the questions. */
export function FeelLine({ fatigue, soreness, onEdit }: FeelLineProps) {
  const answers = [
    { name: texts("Feel.Line.Fatigue"), value: fatigue, most: 10 },
    { name: texts("Feel.Line.Soreness"), value: soreness, most: 6 },
  ].filter(({ value }) => value !== null);
  return (
    <p className="feel-line">
      <span>
        {answers.length === 0
          ? texts("Feel.Line.None")
          : answers.map(({ name, value, most }, at) => (
              <span key={name}>
                {at > 0 && " · "}
                {name} <strong className="num">{value}</strong>
                {`/${most}`}
              </span>
            ))}
      </span>
      <Button small onClick={onEdit}>
        {texts(answers.length === 0 ? "Feel.Line.Note" : "Feel.Line.Edit")}
      </Button>
    </p>
  );
}

import { useId } from "react";
import { Button } from "../../components/Button";
import { type DurationCard, durationCardMinutes, durationCardOfferedMinutes } from "../../rules/duration-card";
import { correctTexts } from "./words";

export interface DurationCardViewProps {
  card: DurationCard;
  /** Takes the duration of the watch; offered only when a typed one differs from it. */
  onTake?: () => void;
  onChange: () => void;
}

const SOURCES = {
  typed: "Duration.Source.Typed",
  watch: "Duration.Source.Watch",
  run: "Duration.Source.Run",
} as const;

/** _DurationCard.cshtml: the duration of a session, under its rating. */
export function DurationCardView({ card, onTake, onChange }: DurationCardViewProps) {
  const title = useId();
  const minutes = durationCardMinutes(card);
  const offered = durationCardOfferedMinutes(card);
  return (
    <section className="card stack-sm" aria-labelledby={title}>
      <h2 className="label" id={title}>
        {correctTexts("Duration.Card.Title")}
      </h2>
      {card.counted ? (
        <p>
          <span className="watch-big num">{minutes}</span> {correctTexts("Unit.Min")}{" "}
          <span className="muted small">
            {"· "}
            {correctTexts(SOURCES[card.counted.origin])}
          </span>
        </p>
      ) : (
        <p className="muted">{correctTexts("Duration.Card.None")}</p>
      )}
      <p className="hint">{correctTexts("Duration.Hint")}</p>
      {onTake && offered !== null && (
        <div className="effort-watch stack-sm">
          <p>
            {correctTexts("Duration.Card.Measured")}{" "}
            <strong className="num">{correctTexts("Steps.Minutes", String(offered))}</strong>
            {"."}
          </p>
          <div className="btn-row">
            <Button small icon="i-check" onClick={onTake}>
              {correctTexts("Duration.Card.Take", String(offered))}
            </Button>
          </div>
        </div>
      )}
      <div className="btn-row">
        <Button small icon="i-edit" onClick={onChange}>
          {correctTexts(card.counted ? "Duration.Card.Change" : "Duration.Card.Add")}
        </Button>
      </div>
    </section>
  );
}

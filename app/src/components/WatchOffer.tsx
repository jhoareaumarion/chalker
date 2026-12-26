import type { ReactNode } from "react";
import { trainingTexts } from "../texts/texts";
import { Button } from "./Button";
import { ButtonRow } from "./ButtonRow";
import { classes } from "./classes";

export interface WatchOfferProps {
  /** « Séance Polar de 18 h 05, 52 min : l’associer ? ». */
  question: string;
  /** « Entraînement · moyenne 131 bpm ». */
  note?: string;
  onLink: () => void;
  onIgnore: () => void;
  /** What a screen reader says of the two buttons, with the workout they are about. */
  linkName?: string;
  ignoreName?: string;
  /** Under the buttons: the way to another workout. */
  children?: ReactNode;
  /** On a card of the list: smaller, above the link of the card. */
  onCard?: boolean;
}

/** A workout of the watch that may be this session. */
export function WatchOffer({
  question,
  note,
  onLink,
  onIgnore,
  linkName,
  ignoreName,
  children,
  onCard,
}: WatchOfferProps) {
  return (
    <div className={classes(onCard ? "watch-offer" : "effort-watch", "stack-sm")}>
      <p className={onCard ? "small" : undefined}>
        <strong>{question}</strong>
      </p>
      {note && <p className="muted small">{note}</p>}
      <ButtonRow>
        <Button small icon="i-check" name={linkName} onClick={onLink}>
          {trainingTexts("Watch.Link")}
        </Button>
        <Button small look="ghost" name={ignoreName} onClick={onIgnore}>
          {trainingTexts("Watch.Ignore")}
        </Button>
      </ButtonRow>
      {children}
    </div>
  );
}

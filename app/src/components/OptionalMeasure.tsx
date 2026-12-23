import { type ReactNode, useRef } from "react";
import { componentTexts } from "../texts/texts";
import { Button } from "./Button";
import { OptionalMark } from "./Field";
import { Icon } from "./Icon";

export interface OptionalMeasureProps {
  /** « Taille ». */
  label: string;
  /** The value, already written, « 178 cm »; null when none is given. */
  value: string | null;
  open: boolean;
  /** Opened without a value, the screen gives it the one its wheel starts from. */
  onOpen: (open: boolean) => void;
  /** « Retirer »: the screen takes the value back, and closes. */
  onRemove: () => void;
  /** The wheel. */
  children: ReactNode;
}

/** A measurement that may be left out: a row that opens on its wheel. */
export function OptionalMeasure({ label, value, open, onOpen, onRemove, children }: OptionalMeasureProps) {
  const summary = useRef<HTMLElement>(null);
  return (
    <details
      className="card choice-group"
      open={open}
      onToggle={(event) => {
        if (event.currentTarget.open !== open) onOpen(event.currentTarget.open);
      }}
    >
      <summary ref={summary}>
        <Icon name="i-chevron" className="choice-group-chev" />
        <span>
          {label}
          <OptionalMark />
        </span>
        <span className="choice-group-count nowrap">{value ?? componentTexts("Measure.Add")}</span>
      </summary>
      <div className="stack-sm">
        {children}
        <Button
          block
          onClick={() => {
            onRemove();
            summary.current?.focus();
          }}
        >
          {componentTexts("Measure.Remove")}
        </Button>
      </div>
    </details>
  );
}

import { useEffect, useId, useRef } from "react";
import { Icon } from "./Icon";

export interface ErrorSummaryProps {
  /** « Le max n'a pas été enregistré : 2 points à corriger ». */
  title: string;
  errors: readonly {
    text: string;
    /** Puts the focus on the field to correct. */
    onSelect: () => void;
  }[];
}

/**
 * At the top of a form that was refused: takes the focus, and leads to each field to correct. Give it a new `key` each
 * time the form is sent, so that it takes the focus again.
 */
export function ErrorSummary({ title, errors }: ErrorSummaryProps) {
  const id = useId();
  const box = useRef<HTMLDivElement>(null);
  useEffect(() => box.current?.focus(), []);
  return (
    <div ref={box} className="alert alert-error error-summary" role="alert" aria-labelledby={id} tabIndex={-1}>
      <Icon name="i-warn" />
      <div className="alert-body">
        <p className="alert-title" id={id}>
          {title}
        </p>
        <ul>
          {errors.map(({ text, onSelect }) => (
            <li key={text}>
              <a
                href={`#${id}`}
                onClick={(event) => {
                  event.preventDefault();
                  onSelect();
                }}
              >
                {text}
              </a>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}

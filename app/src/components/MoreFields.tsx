import { type ReactNode, useState } from "react";

export interface MoreFieldsProps {
  /** « Autre date ou une note ». */
  summary: string;
  /** Opened from the start: one of its fields was refused. */
  open?: boolean;
  children: ReactNode;
}

/** The fields of a form that are seldom filled, folded. */
export function MoreFields({ summary, open = false, children }: MoreFieldsProps) {
  const [opened, setOpened] = useState(open);
  return (
    <details className="mark-more" open={opened} onToggle={(event) => setOpened(event.currentTarget.open)}>
      <summary>{summary}</summary>
      <div className="card stack">{children}</div>
    </details>
  );
}

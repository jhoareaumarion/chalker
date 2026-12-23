import type { ReactNode } from "react";
import { Icon } from "./Icon";

export interface NetBarProps {
  /** Without a network; connected again; what waits to be sent; or what stops it. */
  kind: keyof typeof icons;
  /** « Hors ligne ». */
  title: string;
  notes?: readonly ReactNode[];
  /** « Voir »: a small LinkButton. */
  action?: ReactNode;
}

const icons = { off: "i-offline", on: "i-check", sync: "i-up", warn: "i-warn" } as const;

/** The state of the network and of what it carries, above every page. */
export function NetBar({ kind, title, notes = [], action }: NetBarProps) {
  return (
    <div className={`netbar netbar-${kind}`} role="status">
      <Icon name={icons[kind]} />
      <p className="netbar-text">
        <strong>{title}</strong>
        {notes.map((note, at) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: fixed lines.
          <span key={at} className="netbar-sub">
            {note}
          </span>
        ))}
      </p>
      {action}
    </div>
  );
}

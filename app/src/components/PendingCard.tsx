import type { ReactNode } from "react";
import { Icon } from "./Icon";

export interface PendingCardProps {
  /** « Nouveau max ». */
  title: string;
  /** « En attente ». */
  state: string;
  /** Small buttons. */
  actions: ReactNode;
}

/** Something typed that is on this phone alone: an item of a <ul>. */
export function PendingCard({ title, state, actions }: PendingCardProps) {
  return (
    <li className="card netcard-pending">
      <h2 className="item-title">{title}</h2>
      <p className="netcard-state">
        <Icon name="i-up" small /> <strong>{state}</strong>
      </p>
      <div className="netcard-actions">{actions}</div>
    </li>
  );
}

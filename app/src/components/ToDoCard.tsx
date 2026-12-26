import type { ReactNode } from "react";
import { Icon } from "./Icon";
import { StretchedLink } from "./StretchedLink";

export interface ToDoCardProps {
  /** « Renfo + Force 20′ ». */
  title: string;
  /** Where the card leads. Without it, the action covers the card: give it `stretched`. */
  href?: string;
  /** « Prévue aujourd’hui ». */
  context: string;
  /** A second line under it: the class it was prepared for. */
  detail?: string;
  /** The movements of a plan: « Back squat, Walking lunge, Arch hold », and how many more: « +2 ». */
  movements?: { names: string; more?: string };
  /** RunChip, RateChip, RpeChip or a small LinkButton; none while there is nothing to do with it. */
  action?: ReactNode;
}

/** Something to do now: an item of ToDoRow. */
export function ToDoCard({ title, href, context, detail, movements, action }: ToDoCardProps) {
  return (
    <li>
      <article className="card card-link todo-card">
        <h3 className="item-title item-title-split">
          {href ? <StretchedLink href={href}>{title}</StretchedLink> : title}
          <Icon name="i-chevron" className="session-head-chev" />
        </h3>
        <p className="muted small num">{context}</p>
        {detail && <p className="muted small num">{detail}</p>}
        {movements && (
          <p className="small todo-moves">
            {movements.names}
            {movements.more && (
              <>
                {" "}
                <span className="muted">{movements.more}</span>
              </>
            )}
          </p>
        )}
        {action && <p className="todo-action">{action}</p>}
      </article>
    </li>
  );
}

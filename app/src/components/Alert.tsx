import type { ReactNode } from "react";
import { classes } from "./classes";
import { Icon, type IconName } from "./Icon";

const icons = { info: "i-info", success: "i-check", warn: "i-warn", error: "i-warn", pr: "i-check" } as const;

export interface AlertProps {
  children?: ReactNode;
  title?: string;
  /** "info" when nothing is given. "pr": a new record, the only one filled with the accent. */
  kind?: keyof typeof icons;
  /** Replaces the icon of its kind. */
  icon?: IconName;
  /** Read by a screen reader when it appears: "status" after a save, "alert" for a form that is refused. "note" beside a text. */
  role?: "status" | "alert" | "note";
  /** A button at the end. */
  action?: ReactNode;
}

/** A message on the page. With a title its children are paragraphs; without one they are its text. */
export function Alert({ children, title, kind = "info", icon = icons[kind], role, action }: AlertProps) {
  return (
    <div className={classes("alert", kind !== "info" && `alert-${kind}`)} role={role}>
      <Icon name={icon} />
      {title ? (
        <div className="alert-body">
          <p className="alert-title">{title}</p>
          {children}
        </div>
      ) : (
        <p className="alert-body">{children}</p>
      )}
      {action}
    </div>
  );
}

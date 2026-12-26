import type { ReactNode } from "react";
import { classes } from "./classes";
import { Icon } from "./Icon";

const looks = {
  "pr-past": { className: "tag-pr-past", icon: undefined },
  error: { className: "tag-error", icon: "i-warn" },
  modified: { className: "tag-modified", icon: "i-edit" },
  warn: { className: "tag-modified", icon: "i-warn" },
} as const;

/**
 * A few words in a box: the kind of a part, a state. `look`: "error" for a part with a refused field, "modified" for a
 * benchmark that was changed, "warn" for an app whose connection is lost. For a load, MaxTag; for a record, RecordTag.
 */
export function Tag({ children, look }: { children: ReactNode; look?: keyof typeof looks }) {
  const { className, icon } = look ? looks[look] : {};
  return (
    <span className={classes("tag", className)}>
      {icon && <Icon name={icon} small />}
      {children}
    </span>
  );
}

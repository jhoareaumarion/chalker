import type { ReactNode } from "react";
import { Icon } from "./Icon";

/** Something to know about what was typed, which does not stop saving. The control may point to its `id`. */
export function FieldNote({ id, children }: { id?: string; children: ReactNode }) {
  return (
    <p className="hint score-info" id={id}>
      <Icon name="i-info" /> <span>{children}</span>
    </p>
  );
}

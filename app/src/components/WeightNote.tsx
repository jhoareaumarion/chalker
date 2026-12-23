import type { ReactNode } from "react";
import { Icon } from "./Icon";

/** What the weight of the athlete says about a lift; for information. The first line has the icon. */
export function WeightNote({ children, icon }: { children: ReactNode; icon?: boolean }) {
  return (
    <p className="small weight-context">
      {icon && <Icon name="i-info" small />}
      <span>{children}</span>
    </p>
  );
}

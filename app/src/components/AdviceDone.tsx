import type { ReactNode } from "react";
import { Icon } from "./Icon";

/** What was changed in the session, in SessionAdvice: « Charges et volume du WOD −25 % ». */
export function AdviceDone({ children }: { children: ReactNode }) {
  return (
    <p className="prep-why">
      <Icon name="i-check" />
      {children}
    </p>
  );
}

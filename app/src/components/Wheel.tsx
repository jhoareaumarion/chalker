import type { ReactNode } from "react";

/** A value chosen by turning: its children are WheelColumn. */
export function Wheel({ name, children }: { name: string; children: ReactNode }) {
  return (
    // biome-ignore lint/a11y/useSemanticElements: a fieldset has a legend, drawn above it by the screen.
    <div className="wheel" role="group" aria-label={name}>
      {children}
    </div>
  );
}

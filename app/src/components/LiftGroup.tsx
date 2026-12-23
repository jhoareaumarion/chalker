import { type ReactNode, useId } from "react";

/** The lifts of a family on one card, « Squat »: its children are LiftRow. */
export function LiftGroup({ name, children }: { name: string; children: ReactNode }) {
  const id = useId();
  return (
    <section className="card lift-group" aria-labelledby={id}>
      <h2 className="lift-group-title" id={id}>
        {name}
      </h2>
      <ul>{children}</ul>
    </section>
  );
}

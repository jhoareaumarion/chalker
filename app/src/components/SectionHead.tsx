import type { ReactNode } from "react";

/** The title of a section, an <h2>, with its link at the end of the line. */
export function SectionHead({ id, title, link }: { id?: string; title: ReactNode; link?: ReactNode }) {
  return (
    <div className="section-head">
      <h2 id={id}>{title}</h2>
      {link}
    </div>
  );
}

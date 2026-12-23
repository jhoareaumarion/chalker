export interface PartHeadingProps {
  /** « AMRAP 12′ », « Effort ». */
  children: string;
  /** "p" on a card of a list, which already has a title. */
  level?: "h2" | "h3" | "p";
  id?: string;
}

/** The title of a part of a session, or of a block beside the parts. */
export function PartHeading({ children, level: Level = "h2", id }: PartHeadingProps) {
  return (
    <Level className="part-label" id={id}>
      <span className="part-kind">{children}</span>
    </Level>
  );
}

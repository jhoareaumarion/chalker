import { LinkButton } from "./LinkButton";

export interface PaginationProps {
  /** Where the list stands: « Séances 1 à 20 sur 47 ». */
  position: string;
  /** The link to what follows; none on the last page. */
  next?: { href: string; text: string };
}

export function Pagination({ position, next }: PaginationProps) {
  return (
    <>
      <p className="muted center num">{position}</p>
      {next && (
        <LinkButton block href={next.href}>
          {next.text}
        </LinkButton>
      )}
    </>
  );
}

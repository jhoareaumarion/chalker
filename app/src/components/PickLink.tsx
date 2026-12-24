import type { ReactNode } from "react";

export interface PickLinkProps {
  /** « AMRAP ». */
  name: string;
  /** Its pictogram. */
  picture?: ReactNode;
  /** « Max de tours ». */
  note?: string;
  /** Another page, or `onClick`: the next step of the same one. */
  href?: string;
  onClick?: () => void;
}

/** A tile that leads on, in one tap: an item of Picks. For a tile to tick, Pick. */
export function PickLink({ name, picture, note, href = "#", onClick }: PickLinkProps) {
  return (
    <li>
      <a
        className="pick"
        href={href}
        onClick={
          onClick &&
          ((event) => {
            event.preventDefault();
            onClick();
          })
        }
      >
        {picture}
        <span className="pick-name">{name}</span>
        {note && <span className="pick-note num">{note}</span>}
      </a>
    </li>
  );
}

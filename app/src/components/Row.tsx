import type { ReactNode, Ref } from "react";
import { classes } from "./classes";
import { Icon } from "./Icon";

export interface RowProps {
  title: ReactNode;
  /** A second line, smaller. */
  note?: ReactNode;
  /** The row is then a link. */
  href?: string;
  /** Before the title: an icon, a picture, a state. */
  start?: ReactNode;
  /** At the end: a date, a state. A link ends with a chevron when nothing is given. */
  end?: ReactNode;
  /** Dims the title: a skill that is locked. */
  locked?: boolean;
  linkRef?: Ref<HTMLAnchorElement> | undefined;
}

/** One item of a List. */
export function Row({ title, note, href, start, end = href && <Icon name="i-chevron" />, locked, linkRef }: RowProps) {
  const className = classes("row", locked && "is-locked");
  const content = (
    <>
      {start}
      <span className="row-main">
        <span className="row-title">{title}</span>
        {note && (
          <>
            <br />
            <span className="muted small num">{note}</span>
          </>
        )}
      </span>
      {end && <span className="row-end">{end}</span>}
    </>
  );
  return (
    <li>
      {href ? (
        <a ref={linkRef} className={className} href={href}>
          {content}
        </a>
      ) : (
        <div className={className}>{content}</div>
      )}
    </li>
  );
}

import type { MouseEvent, ReactNode, Ref } from "react";
import { classes } from "./classes";
import { Icon } from "./Icon";

export interface RowProps {
  title: ReactNode;
  /** A second line, smaller. */
  note?: ReactNode;
  /** The row is then a link. */
  href?: string;
  /** Without `href`, the row is then a button: it opens a part of the same screen. */
  onClick?: (event: MouseEvent) => void;
  /** Before the title: an icon, a picture, a state. */
  start?: ReactNode;
  /** At the end: a date, a state. A link ends with a chevron when nothing is given. */
  end?: ReactNode;
  /** Dims the title: a skill that is locked. */
  locked?: boolean;
  /** What it names is under way: a half ring turns at its end. */
  busy?: boolean;
  /** A button beside the link, not in it: an IconButton. */
  action?: ReactNode;
  linkRef?: Ref<HTMLAnchorElement> | undefined;
}

/** One item of a List. */
export function Row(props: RowProps) {
  const {
    title,
    note,
    href,
    onClick,
    start,
    end = (href || onClick) && <Icon name="i-chevron" />,
    locked,
    busy,
    action,
    linkRef,
  } = props;
  const className = classes("row", locked && "is-locked", busy && "is-busy");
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
    <li className={action ? "row-split" : undefined}>
      {href ? (
        <a ref={linkRef} className={className} href={href} onClick={onClick}>
          {content}
        </a>
      ) : onClick ? (
        <button type="button" className={classes(className, "row-button")} onClick={onClick}>
          {content}
        </button>
      ) : (
        <div className={className}>{content}</div>
      )}
      {action}
    </li>
  );
}

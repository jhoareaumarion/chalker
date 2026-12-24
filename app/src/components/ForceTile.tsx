import type { ReactNode } from "react";
import { buttonClass } from "./buttonLook";
import { Icon, type IconName } from "./Icon";
import { LiftPictogram } from "./LiftPictogram";
import { StretchedLink } from "./StretchedLink";

export interface ForceTileProps {
  href: string;
  /** « Force ». */
  label: string;
  /** The whole tile in words, for a screen reader. */
  name: string;
  /** Draws the lift: « Back squat ». */
  lift?: string;
  /** « Back squat · 1RM ». */
  subject: string;
  /** « 105 → ≈ 110 kg ». */
  value: string;
  /** « +5 % ». */
  gain?: string;
  /** « + 2 autres PR à tenter »: a TextLink. */
  more?: ReactNode;
  /** « Prévoir »; `name` for a screen reader: « Prévoir une séance PR de Back squat ». */
  action?: { text: string; href: string; name?: string; icon?: IconName };
}

/** The lift to work on next: the first item of a <ul className="kpi-grid">, across its width. */
export function ForceTile({ href, label, name, lift, subject, value, gain, more, action }: ForceTileProps) {
  return (
    <li className="card card-link kpi prog-force">
      <h3 className="kpi-label">
        <StretchedLink href={href} name={name}>
          {label}
        </StretchedLink>
        <Icon name="i-chevron" className="kpi-chev" />
      </h3>
      <div className="prog-force-body">
        {lift && <LiftPictogram lift={lift} />}
        <div className="prog-force-main">
          <p className="kpi-sub small muted">{subject}</p>
          <p className="kpi-value num">
            {value}
            {gain && (
              <>
                {" "}
                <span className="prog-gain">{gain}</span>
              </>
            )}
          </p>
        </div>
      </div>
      {(more || action) && (
        <div className="prog-foot">
          {more ? <span className="small">{more}</span> : <span />}
          {action && (
            <a className={buttonClass({ small: true }, "prog-action")} href={action.href} aria-label={action.name}>
              <Icon name={action.icon ?? "i-trophy"} />
              {action.text}
            </a>
          )}
        </div>
      )}
    </li>
  );
}

import { type ButtonLook, buttonClass } from "./buttonLook";
import { Icon, type IconName } from "./Icon";

export interface IconLinkProps {
  href: string;
  icon: IconName;
  /** Where it leads, for a screen reader: « Modifier la séance ». */
  name: string;
  /** The short text shown under a mouse. */
  title?: string;
  look?: ButtonLook;
}

/** A square link with an icon alone. */
export function IconLink({ href, icon, name, title, look }: IconLinkProps) {
  return (
    <a className={buttonClass({ look }, "btn-icon")} href={href} aria-label={name} title={title}>
      <Icon name={icon} />
    </a>
  );
}

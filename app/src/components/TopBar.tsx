import { common } from "../texts/texts";
import { BrandMark } from "./BrandMark";
import { Icon, type IconName } from "./Icon";

export interface TopBarProps {
  tabs: readonly { href: string; icon: IconName; text: string; current?: boolean }[];
}

/**
 * The main navigation: the tab bar at the bottom of a phone; on a wide screen the tabs are in the top bar, beside the
 * wordmark. The .page element comes right after it.
 */
export function TopBar({ tabs }: TopBarProps) {
  return (
    <header className="topbar">
      <a className="brand" href={tabs[0]?.href}>
        <BrandMark /> {common("App.Name")}
      </a>
      <nav className="mainnav" aria-label={common("Nav.Label")}>
        <ul>
          {tabs.map(({ href, icon, text, current }) => (
            <li key={href}>
              <a href={href} aria-current={current ? "page" : undefined}>
                <Icon name={icon} />
                <span>{text}</span>
              </a>
            </li>
          ))}
        </ul>
      </nav>
    </header>
  );
}

import type { ReactNode } from "react";

export interface LinkTab {
  href: string;
  text: ReactNode;
  current?: boolean;
}

/** Tabs that are links, one address each: « 1RM », « 3RM », « 5RM ». */
export function LinkTabs({ name, tabs }: { name: string; tabs: readonly LinkTab[] }) {
  return (
    <nav aria-label={name}>
      <ul className="tabs">
        {tabs.map(({ href, text, current }) => (
          <li key={href}>
            <a href={href} aria-current={current ? "page" : undefined}>
              {text}
            </a>
          </li>
        ))}
      </ul>
    </nav>
  );
}

import type { LinkTab } from "./LinkTabs";

/** The pages of a section, at the top of each: « PR », « Progrès », « Lifts ». */
export function SectionLinks({ name, links }: { name: string; links: readonly LinkTab[] }) {
  return (
    <nav className="anchor-bar" aria-label={name}>
      <ul>
        {links.map(({ href, text, current }) => (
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

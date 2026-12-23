import { type Skillset, skillsetClass } from "./skillset";

export interface ChipLinksProps {
  /** « Aller à un skillset ». */
  name: string;
  links: readonly { href: string; text: string; skillset?: Skillset }[];
}

/** Short links on one line, which wrap: to the skillsets of a page. */
export function ChipLinks({ name, links }: ChipLinksProps) {
  return (
    <nav aria-label={name}>
      <ul className="chip-row">
        {links.map(({ href, text, skillset }) => (
          <li key={href}>
            <a className={skillsetClass(skillset)} href={href}>
              {text}
            </a>
          </li>
        ))}
      </ul>
    </nav>
  );
}

import { useEffect, useRef, useState } from "react";

export interface AnchorBarProps {
  /** « Sections de la page ». */
  name: string;
  /** The id of each section and its name; the sections have the class anchor-target. */
  sections: readonly { id: string; text: string }[];
}

/** The sections of a page, all shown: a tap goes to one, and the one on screen is marked as the page scrolls. */
export function AnchorBar({ name, sections }: AnchorBarProps) {
  const bar = useRef<HTMLElement>(null);
  const [current, setCurrent] = useState(sections[0]?.id);
  const ids = sections.map(({ id }) => id).join(" ");
  useEffect(() => {
    const targets = ids.split(" ").flatMap((id) => document.getElementById(id) ?? []);
    const choose = () => {
      // The last section that has started under the bar, else the first; a tap stops it at its scroll margin.
      const line = (bar.current?.getBoundingClientRect().bottom ?? 0) + 17;
      const started = targets.filter((target) => {
        const landing = Number.parseFloat(getComputedStyle(target).scrollMarginTop) || 0;
        return target.getBoundingClientRect().top <= Math.max(line, landing + 1);
      });
      // At the bottom of a short page the last section never reaches the line: it is the current one.
      const atEnd = innerHeight + scrollY >= document.documentElement.scrollHeight - 2;
      setCurrent((atEnd && scrollY > 0 ? targets.at(-1) : (started.at(-1) ?? targets[0]))?.id);
    };
    choose();
    addEventListener("scroll", choose, { passive: true });
    return () => removeEventListener("scroll", choose);
  }, [ids]);
  return (
    <nav ref={bar} className="anchor-bar" aria-label={name}>
      <ul>
        {sections.map(({ id, text }) => (
          <li key={id}>
            <a
              href={`#${id}`}
              aria-current={id === current ? "true" : undefined}
              onClick={(event) => {
                // The address stays the app's.
                event.preventDefault();
                document.getElementById(id)?.scrollIntoView();
              }}
            >
              {text}
            </a>
          </li>
        ))}
      </ul>
    </nav>
  );
}

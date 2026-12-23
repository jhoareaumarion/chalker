import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { skillTexts } from "../texts/texts";
import { classes } from "./classes";
import { ProgressRing } from "./ProgressRing";
import { SwipeArrow } from "./SwipeArrow";
import { type Skillset, skillsetClass } from "./skillset";
import { reachOf, stopsOf, useSwipeRow } from "./useSwipeRow";

export interface SkillsetPickerProps {
  skillsets: readonly {
    skillset: Skillset;
    /** « Tirage ». */
    name: string;
    href: string;
    achieved: number;
    started?: number;
    total: number;
  }[];
  current: Skillset;
}

/** How many are on screen. */
const shownTogether = 3;

/** The skillsets above the tree of one: three on screen, the others by a swipe or the arrows. */
export function SkillsetPicker({ skillsets, current }: SkillsetPickerProps) {
  const { row, before, after, move, sync } = useSwipeRow();
  const [first, setFirst] = useState(0);
  // Wide screens show them all: neither arrows nor dots.
  const [wide, setWide] = useState(false);
  useEffect(() => {
    const media = matchMedia("(min-width: 50rem)");
    const change = () => setWide(media.matches);
    change();
    media.addEventListener("change", change);
    return () => media.removeEventListener("change", change);
  }, []);
  const see = () => {
    sync();
    const list = row.current;
    const width = list?.firstElementChild instanceof HTMLElement ? list.firstElementChild.offsetWidth : 0;
    if (!list || width === 0) return;
    // The last step is shorter than a skillset, so the end is read on its own.
    const atEnd = list.scrollLeft >= reachOf(list) - 1 && reachOf(list) > 1;
    setFirst(atEnd ? skillsets.length - shownTogether : Math.round(list.scrollLeft / width));
  };
  const seen = useRef(see);
  seen.current = see;
  // Opens on the group of the current one, unless it is already in sight.
  const at = skillsets.findIndex(({ skillset }) => skillset === current);
  useLayoutEffect(() => {
    const list = row.current;
    const item = list?.children[at];
    if (!list || !(item instanceof HTMLElement)) return;
    const stops = stopsOf(list);
    const left =
      item.offsetLeft - (list.firstElementChild instanceof HTMLElement ? list.firstElementChild.offsetLeft : 0);
    if (left < list.scrollLeft - 1 || left + item.offsetWidth > list.scrollLeft + list.clientWidth + 1) {
      list.scrollLeft = stops[at - (at % shownTogether)] ?? 0;
    }
    seen.current();
  }, [at, row]);
  const step = (way: -1 | 1) => {
    if (!row.current) return;
    move(
      stopsOf(row.current).filter(
        (_, place) => (place - first) % shownTogether === 0 || place === skillsets.length - 1,
      ),
      way,
    );
  };
  return (
    <nav className="family-picker" aria-label={skillTexts("Skillsets")}>
      <SwipeArrow way={-1} name={skillTexts("Skillsets.Previous")} hidden={wide} inactive={!before} onStep={step} />
      <ul
        ref={row}
        className={classes("picker-row", before && "more-before", after && "more-after")}
        onScroll={() => seen.current()}
      >
        {skillsets.map(({ skillset, name, href, ...progress }) => (
          <li key={skillset}>
            <a className={skillsetClass(skillset)} href={href} aria-current={skillset === current ? "page" : undefined}>
              <span className="picker-name">{name}</span> <ProgressRing {...progress} />
            </a>
          </li>
        ))}
      </ul>
      <SwipeArrow way={1} name={skillTexts("Skillsets.Next")} hidden={wide} inactive={!after} onStep={step} />
      <div className="picker-dots" aria-hidden="true" hidden={wide}>
        {skillsets.map(({ skillset }, place) => (
          <i
            key={skillset}
            className={classes(
              skillsetClass(skillset),
              skillset === current && "is-current",
              place >= first && place < first + shownTogether && "is-shown",
            )}
          />
        ))}
      </div>
    </nav>
  );
}

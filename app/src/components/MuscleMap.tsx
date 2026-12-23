import { useId, useInsertionEffect, useMemo } from "react";
import { bodyMap } from "../design";
import { classes } from "./classes";

export type Muscle =
  | "quads"
  | "glutes"
  | "hamstrings"
  | "calves"
  | "erectors"
  | "abs"
  | "lats"
  | "traps"
  | "pecs"
  | "delts"
  | "biceps"
  | "triceps"
  | "forearms";

/** How much each muscle works, 3 the most; the ones left out do not. */
export type MuscleIntensities = Readonly<Partial<Record<Muscle, 1 | 2 | 3>>>;

/** The colours: orange for the muscles of a session and the fatigue, or those of the volume or of the priority. */
export type MusclePalette = "volume" | "priority";

export interface MuscleMapProps {
  muscles: MuscleIntensities;
  palette?: MusclePalette | undefined;
  /** "tile": small, in a tile of the home page. */
  size?: "tile";
}

const defs = bodyMap.slice(bodyMap.indexOf("<defs>"), bodyMap.indexOf("</defs>") + "</defs>".length);
const drawing = bodyMap.slice(
  bodyMap.indexOf(">", bodyMap.indexOf('<svg class="bodymap"')) + 1,
  bodyMap.indexOf("</svg>"),
);

/** The body, front and back, its muscles coloured. A drawing only: the muscles are also written beside it. */
export function MuscleMap({ muscles, palette, size }: MuscleMapProps) {
  const prefix = useId();
  // The colours are gradients that every map of the page refers to: one set, for all.
  useInsertionEffect(() => {
    if (!document.querySelector(".bm-defs")) {
      document.body.insertAdjacentHTML(
        "beforeend",
        `<svg class="bm-defs" aria-hidden="true" focusable="false">${defs}</svg>`,
      );
    }
  }, []);
  const map = useMemo(
    () =>
      drawing
        .replaceAll('<g id="', `<g id="${prefix}-`)
        .replaceAll(
          /data-muscle="([a-z]+)" data-intensity="0"/g,
          (_, muscle: string) => `data-intensity="${new Map(Object.entries(muscles)).get(muscle) ?? 0}"`,
        ),
    [prefix, muscles],
  );
  return (
    <svg
      className={classes("bodymap", palette && `map-${palette}`, size && "prog-map")}
      viewBox="0 0 168 210"
      aria-hidden="true"
      focusable="false"
      // biome-ignore lint/security/noDangerouslySetInnerHtml: a file of the design system, not a text of an athlete.
      dangerouslySetInnerHTML={{ __html: map }}
    />
  );
}

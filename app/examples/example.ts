import type { ReactNode } from "react";

/** The components beside the specimen they must look like: a part of a page of the design system. */
export interface Example {
  /** The id of the title of its section in the specimen page. */
  section: string;
  /** Which .spec-demo of that section, from 0; the whole section when it has none. */
  demo?: number;
  /** The children of the demo it draws, as a selector, when it does not draw them all. */
  only?: string;
  /** What the app does not draw, as selectors, each with the reason. */
  without?: Record<string, string>;
  /** What the screenshot shows; the page by default. */
  target?: string;
  /** Drawn in place of the whole page of specimens/frames/, given by its name, instead of a section. */
  frame?: string;
  render: () => ReactNode;
}

/** The examples of one page of specimens. */
export interface Examples {
  /** The page, in the design system's specimens/. */
  specimen: string;
  examples: Example[];
  /** The sections nothing draws, each with the reason. */
  leftOut?: Record<string, string>;
}

/** Marks everything that belongs to this page: the built app must not hold it (e2e/build.spec.ts). */
export const marker = "chalker-examples";

export function nameOf({ section, demo, frame, only }: Example): string {
  return frame
    ? `frame-${frame}`
    : [section, demo ?? 0, only?.replace(/[^\w-]+/g, "_")].filter((x) => x !== undefined).join("-");
}

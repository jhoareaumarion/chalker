/** The space between the children of a block: 8, 16 or 24 px. */
export type Gap = "sm" | "md" | "lg";

export function gapClass(gap: Gap | undefined): string | undefined {
  return gap && (gap === "md" ? "stack" : `stack-${gap}`);
}

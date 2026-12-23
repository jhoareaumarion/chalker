import { iconSprite } from "./design";

/** An icon of the design system, always beside a text that says the same. */
export function Icon({ name }: { name: `i-${string}` }) {
  return (
    <svg className="icon" aria-hidden="true" focusable="false">
      <use href={`${iconSprite}#${name}`} />
    </svg>
  );
}

import type { ReactNode } from "react";

/** A link to another question of the entry, which has no address of its own. */
export function StepLink({
  className,
  onOpen,
  children,
}: {
  className?: string;
  onOpen: () => void;
  children: ReactNode;
}) {
  return (
    // biome-ignore lint/a11y/useValidAnchor: it leads to another page, as the links of the site do.
    <a
      className={className}
      href="#"
      onClick={(event) => {
        event.preventDefault();
        onOpen();
      }}
    >
      {children}
    </a>
  );
}

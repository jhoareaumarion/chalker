import type { ReactNode } from "react";
import { ActionMenu, type MenuAction } from "./ActionMenu";
import { IconButton } from "./IconButton";
import { IconLink } from "./IconLink";
import { PartHeading } from "./PartHeading";

export interface PartCardProps {
  /** « AMRAP 12′ ». */
  title: string;
  level?: "h2" | "h3";
  /** After the title: « Modifiée ». */
  tag?: ReactNode;
  /** Where the pencil leads: an address, or `onOpen` for a page that has none. */
  edit: { name: string } & ({ href: string; onOpen?: undefined } | { onOpen: () => void; href?: undefined });
  /** The menu in the corner: moves and removes the part. */
  menu: { name: string; actions: readonly MenuAction[] };
  children: ReactNode;
}

/** A part of a session that is being corrected. */
export function PartCard({ title, level = "h2", tag, edit, menu, children }: PartCardProps) {
  return (
    <section className="card stack-sm">
      <div className="session-head">
        <PartHeading level={level}>{title}</PartHeading>
        {tag}
        <span className="row-end session-head-chev beside-menu">
          {edit.onOpen ? (
            <IconButton look="ghost" icon="i-edit" name={edit.name} onClick={edit.onOpen} />
          ) : (
            <IconLink look="ghost" icon="i-edit" href={edit.href} name={edit.name} />
          )}
        </span>
        <ActionMenu name={menu.name} actions={menu.actions} />
      </div>
      {children}
    </section>
  );
}

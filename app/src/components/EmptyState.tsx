import type { ReactNode } from "react";
import { BrandMark } from "./BrandMark";
import { classes } from "./classes";
import { Icon, type IconName } from "./Icon";

export interface EmptyStateProps {
  /** An icon, or the drawing of the wordmark on the first screen. */
  picture: IconName | "brand";
  title: string;
  /** Its text, and the one action that fills the page, a Button or a LinkButton. */
  children?: ReactNode;
  /** The level of the title: 1 when it is the title of the page. */
  level?: 1 | 2;
  /** Alone on its page: centred in the height of the screen. */
  screen?: boolean;
}

/** What a page or a block will show, when there is nothing yet. */
export function EmptyState({ picture, title, children, level = 2, screen }: EmptyStateProps) {
  const Title = `h${level}` as const;
  return (
    <div className={classes("empty", screen && "empty-screen")}>
      {picture === "brand" ? <BrandMark /> : <Icon name={picture} />}
      <Title>{title}</Title>
      {children}
    </div>
  );
}

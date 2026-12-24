import type { ReactNode } from "react";
import { componentTexts } from "../texts/texts";
import { IconLink } from "./IconLink";

export interface BackTitleProps {
  href: string;
  /** Where it leads, for a screen reader; « Retour » when nothing is given. */
  backName?: string;
  title: ReactNode;
  /** After the title: the figure of a movement. */
  picture?: ReactNode;
}

/** The title of a page that has a parent, with the way back. */
export function BackTitle({ href, backName = componentTexts("Back"), title, picture }: BackTitleProps) {
  return (
    <div className="back-title">
      <IconLink href={href} icon="i-back" name={backName} look="ghost" />
      <h1>{title}</h1>
      {picture}
    </div>
  );
}

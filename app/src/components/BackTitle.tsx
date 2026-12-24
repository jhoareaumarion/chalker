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
  /** The watch it comes from, under the title: « Polar Vantage V3 ». */
  source?: string | undefined;
  /** At the end of the line: a Tag. */
  children?: ReactNode;
}

/** The title of a page that has a parent, with the way back. */
export function BackTitle(props: BackTitleProps) {
  const { href, backName = componentTexts("Back"), title, picture, source, children } = props;
  return (
    <div className="back-title">
      <IconLink href={href} icon="i-back" name={backName} look="ghost" />
      {source ? (
        <div className="row-main">
          <h1>{title}</h1>
          <p className="muted small data-source">{source}</p>
        </div>
      ) : (
        <h1>{title}</h1>
      )}
      {picture}
      {children}
    </div>
  );
}

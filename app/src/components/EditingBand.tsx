import { componentTexts } from "../texts/texts";
import { LinkButton } from "./LinkButton";

/** Says that a session is being corrected, at the top of the page, which it tints. `href`: where « Annuler » leads. */
export function EditingBand({ href }: { href: string }) {
  return (
    <div className="editing-band" role="status">
      <strong>{componentTexts("Editing")}</strong>
      <LinkButton small icon="i-x" href={href}>
        {componentTexts("Cancel")}
      </LinkButton>
    </div>
  );
}

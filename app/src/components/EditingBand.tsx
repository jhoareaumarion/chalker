import { componentTexts } from "../texts/texts";
import { Button } from "./Button";
import { LinkButton } from "./LinkButton";

/**
 * Says that a session is being corrected, at the top of the page, which it tints. « Annuler » leads to `href`, or calls
 * `onCancel`; without either, the band only says it.
 */
export function EditingBand({ href, onCancel }: { href?: string; onCancel?: () => void }) {
  return (
    <div className="editing-band" role="status">
      <strong>{componentTexts("Editing")}</strong>
      {onCancel && (
        <Button small icon="i-x" onClick={onCancel}>
          {componentTexts("Cancel")}
        </Button>
      )}
      {href !== undefined && (
        <LinkButton small icon="i-x" href={href}>
          {componentTexts("Cancel")}
        </LinkButton>
      )}
    </div>
  );
}

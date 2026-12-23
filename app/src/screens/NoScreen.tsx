import { EmptyState } from "../components/EmptyState";
import type { IconName } from "../components/Icon";
import { common } from "../texts/texts";

/** In place of a screen that the app does not have. */
export function NoScreen({ icon }: { icon: IconName }) {
  return (
    <EmptyState picture={icon} title={common("Screen.None")}>
      <p>{common("Screen.None.Note")}</p>
    </EmptyState>
  );
}

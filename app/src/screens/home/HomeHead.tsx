import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import type { Day } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import { common } from "../../texts/texts";
import { texts } from "./texts";

/** The day and the welcome; the title of Accueil when the name of the athlete is not known. */
export function HomeHead({ today, name }: { today: Day; name?: string | undefined }) {
  return (
    <div className="stack-sm">
      <p className="eyebrow">{frenchDay(today, texts("Date"))}</p>
      <h1>{name ? texts("Welcome", name) : common("Nav.Home")}</h1>
    </div>
  );
}

/** The movements the athlete added that the seed has completed since they last looked (#430). */
export function HomeCompleted({ names, onSeen }: { names: readonly string[]; onSeen: () => void }) {
  if (names.length === 0) return null;
  const listed = names.map((name) => `« ${name} »`).join(", ");
  return (
    <Alert
      role="status"
      action={
        <Button small onClick={onSeen}>
          {texts("Completed.Seen")}
        </Button>
      }
    >
      {texts(names.length === 1 ? "Completed.One" : "Completed.Many", listed)}
    </Alert>
  );
}

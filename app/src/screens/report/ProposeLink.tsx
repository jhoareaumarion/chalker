import { LinkButton } from "../../components/LinkButton";
import { texts } from "./words";

/** To propose for everyone a movement that the athlete adds: the report, filled in with its name. */
export function ProposeLink({ movement }: { movement: string }) {
  return (
    <LinkButton block look="ghost" href={`#/report/${encodeURIComponent(movement)}`}>
      {texts("Movement.Link")}
    </LinkButton>
  );
}

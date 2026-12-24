import { useEffect } from "react";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { LinkButton } from "../../components/LinkButton";
import { benchmarkCanMark } from "../../rules/benchmark-pages";
import { partTextBenchmarkOf } from "../../rules/part-text";
import type { Session, SessionPart } from "../../rules/session";
import { useStore } from "../../store";
import { useAction } from "../prs/useAction";
import { partWords } from "../sessions/words";
import { marked } from "./marked";
import { unmarkPart } from "./markPart";
import { benchmarkTexts } from "./words";

/** Under a part of a done session that could be an attempt: mark it, or take its mark away. */
export function MarkButton({ session, part }: { session: Session; part: SessionPart }) {
  const { busy, run } = useAction();
  if (session.isPlanned || !benchmarkCanMark(part)) return null;
  return (
    <div>
      {partTextBenchmarkOf(partWords, part) === null ? (
        <LinkButton small icon="i-trophy" href={`#/sessions/${session.id}/parts/${part.position}/benchmark`}>
          {benchmarkTexts("Mark.Button")}
        </LinkButton>
      ) : (
        <Button
          small
          look="ghost"
          icon="i-x"
          busy={busy}
          onClick={() => run(() => unmarkPart(session.id, part.position))}
        >
          {benchmarkTexts("Mark.Remove")}
        </Button>
      )}
    </div>
  );
}

/** « Partie marquée Fran · Rx », on the page of the session, until it is left. */
export function MarkedNotice({ sessionId }: { sessionId: string }) {
  const done = useStore(marked);
  // The page is not shown while the mark is chosen: its effects end then, and when it is left for good.
  useEffect(() => () => marked.set(null), []);
  if (done?.sessionId !== sessionId) return null;
  return <Alert kind="success" role="status" title={benchmarkTexts("Mark.Done", done.name)} />;
}

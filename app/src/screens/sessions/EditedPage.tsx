import { type ReactNode, useState } from "react";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { common } from "../../texts/texts";
import { correctTexts } from "../correct/words";
import { NoScreen } from "../NoScreen";
import { type EditedRead, readEdited } from "./readEdited";

export interface Versioned extends EditedRead {
  /** Whether the session is still the one the page was made from; if not, the page says it, once, and takes it. */
  readonly unchanged: (current: { readonly updatedAt: string } | null) => boolean;
  /** What to say above the form when it changed. */
  readonly conflict: ReactNode;
  /** It could not be written. */
  readonly failed: (failed: boolean) => void;
}

/** The last change this app made to a session from one of these pages: no conflict for the page under it. */
let own: string | null = null;
export const ownChange = (updatedAt: string) => {
  own = updatedAt;
};

/** A page of `id` that writes on it: it says when the session is gone, or changed since it was opened. */
export function Edited({
  id,
  again,
  children,
}: {
  id: string;
  again: "Conflict.Again.Save" | "Conflict.Again.Delete";
  children: (read: Versioned) => ReactNode;
}) {
  const read = useData(readEdited, id);
  if (!read) return null;
  if (read.gone) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Sessions")} />
        <NoScreen icon="i-sessions" />
      </div>
    );
  }
  return (
    <Opened read={read} again={again}>
      {children}
    </Opened>
  );
}

function Opened({
  read,
  again,
  children,
}: {
  read: EditedRead;
  again: "Conflict.Again.Save" | "Conflict.Again.Delete";
  children: (read: Versioned) => ReactNode;
}) {
  const [version, setVersion] = useState(read.row.session.updatedAt);
  const [said, setSaid] = useState(false);
  const [failed, setFailed] = useState(false);
  const unchanged: Versioned["unchanged"] = (current) => {
    if (!current) return false;
    if (current.updatedAt === version || current.updatedAt === own) return true;
    setVersion(current.updatedAt);
    setSaid(true);
    scrollTo(0, 0);
    return false;
  };
  const conflict = (
    <>
      {said && (
        <Alert kind="warn" role="alert">
          {correctTexts("Conflict.Saved", read.summary)} {correctTexts(again)}
        </Alert>
      )}
      {failed && (
        <Alert kind="error" role="alert" title={common("Page.Failed")}>
          <p>{common("Page.Failed.Note")}</p>
        </Alert>
      )}
    </>
  );
  return children({ ...read, unchanged, conflict, failed: setFailed });
}

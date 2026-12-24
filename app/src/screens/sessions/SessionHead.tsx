import { type ReactNode, useEffect, useRef, useState } from "react";
import { Alert } from "../../components/Alert";
import { IconButton } from "../../components/IconButton";
import { IconLink } from "../../components/IconLink";
import { Tag } from "../../components/Tag";
import { TextArea } from "../../components/TextArea";
import { trainingTexts } from "../../texts/texts";
import { correctTexts } from "../correct/words";
import { sessionTexts } from "./words";

/** How long « Séance copiée » stays, in ms. */
const SAID = 4000;

export interface SessionHeadProps {
  /** The address of the page of the session, under which it is corrected and removed. */
  address: string;
  /** A plan whose day has come: « Modifier » opens its parts. */
  due: boolean;
  /** « Jeu. 3 déc. 2026 ». */
  date: string;
  planned: boolean;
  /** The text to paste in a message. A plan is not shared. */
  copied: () => string;
  children?: ReactNode;
}

/** The date of a session, and the button that copies it, above every tab. */
export function SessionHead({ address, due, date, planned, copied, children }: SessionHeadProps) {
  const [state, setState] = useState<"done" | "refused">();
  const field = useRef<HTMLTextAreaElement>(null);

  useEffect(() => {
    if (state === "done") {
      const timer = setTimeout(() => setState(undefined), SAID);
      return () => clearTimeout(timer);
    }
    if (state === "refused") {
      field.current?.focus();
      field.current?.select();
    }
    return undefined;
  }, [state]);

  const copy = async () => {
    setState(undefined);
    try {
      await navigator.clipboard.writeText(copied());
      setState("done");
    } catch {
      setState("refused");
    }
  };

  const done = state === "done";
  return (
    <div className="stack-sm">
      <div className="session-head">
        <p>
          {date}
          {planned && (
            <>
              {" "}
              <Tag>{trainingTexts("Planned")}</Tag>
            </>
          )}
        </p>
        {/* « Modifier » pushes the buttons to the end. */}
        <span className="session-head-chev">
          <IconLink icon="i-edit" href={`#${address}/edit${due ? "/parts" : ""}`} name={correctTexts("Detail.Edit")} />
        </span>
        {!planned && (
          <IconButton icon={done ? "i-check" : "i-copy"} name={sessionTexts("Share.Button")} onClick={copy} />
        )}
        <IconLink look="danger" icon="i-trash" href={`#${address}/delete`} name={correctTexts("Detail.Delete")} />
      </div>
      {!planned && (
        <p className="visually-hidden" role="status">
          {done && `${sessionTexts("Share.Done")} ${sessionTexts("Share.Done.Hint")}`}
        </p>
      )}
      {done && (
        <div aria-hidden="true">
          <Alert kind="success" title={sessionTexts("Share.Done")}>
            <p>{sessionTexts("Share.Done.Hint")}</p>
          </Alert>
        </div>
      )}
      {state === "refused" && (
        <TextArea
          ref={field}
          label={sessionTexts("Share.Field")}
          hint={sessionTexts("Share.Refused")}
          rows={12}
          value={copied()}
          readOnly
        />
      )}
      {children}
    </div>
  );
}

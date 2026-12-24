import { type ReactNode, useEffect, useRef, useState } from "react";
import { Alert } from "../../components/Alert";
import { IconButton } from "../../components/IconButton";
import { Tag } from "../../components/Tag";
import { TextArea } from "../../components/TextArea";
import { trainingTexts } from "../../texts/texts";
import { sessionTexts } from "./words";

/** How long « Séance copiée » stays, in ms. */
const SAID = 4000;

export interface SessionHeadProps {
  /** « Jeu. 3 déc. 2026 ». */
  date: string;
  planned: boolean;
  /** The text to paste in a message. A plan is not shared. */
  copied: () => string;
  children?: ReactNode;
}

/** The date of a session, and the button that copies it, above every tab. */
export function SessionHead({ date, planned, copied, children }: SessionHeadProps) {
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
        {!planned && (
          <>
            {/* The place of « Modifier » (M53): it pushes the buttons to the end. */}
            <span className="session-head-chev" />
            <IconButton icon={done ? "i-check" : "i-copy"} name={sessionTexts("Share.Button")} onClick={copy} />
          </>
        )}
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

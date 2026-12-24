import { useState } from "react";
import { useToday } from "../../clock";
import { ActionBar } from "../../components/ActionBar";
import { EmptyState } from "../../components/EmptyState";
import { LinkButton } from "../../components/LinkButton";
import { useData } from "../../data/useData";
import { page } from "../../page";
import stepsFr from "../../texts/steps.fr.json";
import { common, reader } from "../../texts/texts";
import { readSessions } from "./readSessions";
import { SessionList } from "./SessionList";
import { sessionTexts } from "./words";

const texts = reader(stepsFr);

function Sessions() {
  const [asked, setAsked] = useState(0);
  const read = useData(readSessions, useToday(), asked);
  return (
    <div className="stack">
      <h1>{common("Nav.Sessions")}</h1>
      {read &&
        (read.all.length > 0 ? (
          <>
            <SessionList {...read} onShow={setAsked} />
            <ActionBar>
              <NewSession />
            </ActionBar>
          </>
        ) : (
          <EmptyState picture="i-sessions" title={sessionTexts("List.Empty.Title")}>
            <p>{sessionTexts("List.Empty.Text")}</p>
            <NewSession block />
          </EmptyState>
        ))}
    </div>
  );
}

function NewSession({ block = false }: { block?: boolean }) {
  return (
    <LinkButton href="#/sessions/choose" look="primary" icon="i-plus" block={block}>
      {texts("New.Button")}
    </LinkButton>
  );
}

export default page("/sessions", Sessions);

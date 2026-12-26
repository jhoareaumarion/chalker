import { useState } from "react";
import { useToday } from "../../clock";
import { ActionBar } from "../../components/ActionBar";
import { EmptyState } from "../../components/EmptyState";
import { LinkButton } from "../../components/LinkButton";
import { useData } from "../../data/useData";
import { page } from "../../page";
import stepsFr from "../../texts/steps.fr.json";
import { common, reader } from "../../texts/texts";
import { NotGoingNotice } from "../bookings/NotGoing";
import { readSessions } from "./readSessions";
import { SessionList } from "./SessionList";
import { sessionTexts } from "./words";

const texts = reader(stepsFr);

function Sessions() {
  const [asked, setAsked] = useState({ from: 0, to: 0 });
  const read = useData(readSessions, useToday(), asked.from, asked.to);
  return (
    <div className="stack">
      <h1>{common("Nav.Sessions")}</h1>
      <NotGoingNotice page="/sessions" />
      {read &&
        (read.all.length > 0 ? (
          <>
            <SessionList {...read} onShow={(from, to) => setAsked({ from, to })} />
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

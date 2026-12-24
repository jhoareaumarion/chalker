import { useState } from "react";
import { useToday } from "../../clock";
import { EmptyState } from "../../components/EmptyState";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { common } from "../../texts/texts";
import { readSessions } from "./readSessions";
import { SessionList } from "./SessionList";
import { sessionTexts } from "./words";

function Sessions() {
  const [asked, setAsked] = useState(0);
  const read = useData(readSessions, useToday(), asked);
  return (
    <div className="stack">
      <h1>{common("Nav.Sessions")}</h1>
      {read &&
        (read.all.length > 0 ? (
          <SessionList {...read} onShow={setAsked} />
        ) : (
          <EmptyState picture="i-sessions" title={sessionTexts("List.Empty.Title")}>
            <p>{sessionTexts("List.Empty.Text")}</p>
          </EmptyState>
        ))}
    </div>
  );
}

export default page("/sessions", Sessions);

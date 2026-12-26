import { timeZone, useToday } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { common } from "../../texts/texts";
import { NoScreen } from "../NoScreen";
import { readSession } from "./readSession";
import { SessionView } from "./SessionView";

function Session({ id }: { id: string }) {
  const read = useData(readSession, id, useToday());
  if (read === null) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Sessions")} />
        <NoScreen icon="i-sessions" />
      </div>
    );
  }
  return read && <SessionView {...read} zone={timeZone()} />;
}

export default page("/sessions/:id", Session);

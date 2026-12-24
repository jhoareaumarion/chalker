import { Fragment } from "react";
import { useToday } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { DayHeading } from "../../components/DayHeading";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { sessionListDay } from "../../rules/session-rows";
import { common } from "../../texts/texts";
import { NoScreen } from "../NoScreen";
import { RowCard } from "../sessions/RowCard";
import { sessionTexts } from "../sessions/words";
import { readHistory } from "./readBenchmarks";
import { benchmarkTexts } from "./words";

/** « Précédents résultats » of a benchmark, every version: BenchmarkHistory.cshtml. */
function History({ benchmark: benchmarkKey }: { benchmark: string }) {
  const today = useToday();
  const read = useData(readHistory, benchmarkKey);
  if (read === null) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Sessions")} />
        <NoScreen icon="i-sessions" />
      </div>
    );
  }
  if (!read) return null;
  const { name, rows, movements, best } = read;
  return (
    <div className="stack">
      <BackTitle href={BACK} backName={benchmarkTexts("Cmp.History.Back")} title={name} />
      <p className="muted">{benchmarkTexts("Cmp.History.Lead")}</p>
      {rows.length === 0 ? (
        <p>{benchmarkTexts("Cmp.History.Empty")}</p>
      ) : (
        <ul className="stack-sm">
          {rows.map((row, at) => {
            const { id, performedOn: day } = row.session;
            const heading = sessionListDay(day, today);
            return (
              <Fragment key={id}>
                {rows[at - 1]?.session.performedOn !== day && (
                  <DayHeading today={day === today}>
                    {day === today ? sessionTexts("List.Today", heading) : heading}
                  </DayHeading>
                )}
                <RowCard row={row} movements={movements} best={row.parts.some((p) => best.has(p.id))} />
              </Fragment>
            );
          })}
        </ul>
      )}
    </div>
  );
}

export default page("/sessions/benchmarks/:benchmark/history", History);

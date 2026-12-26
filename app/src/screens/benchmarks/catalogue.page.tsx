import { useState } from "react";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { EmptyState } from "../../components/EmptyState";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { SearchField } from "../../components/SearchField";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { BENCHMARK_FILTER_MAX_LENGTH, benchmarkRowMatches } from "../../rules/benchmark-pages";
import { trim } from "../../rules/strings";
import { partTexts } from "../../texts/texts";
import { ClassEyebrow } from "../bookings/ClassEyebrow";
import { readCatalogue } from "./readBenchmarks";
import { benchmarkTexts } from "./words";

const TYPES = { for_time: "Type.ForTime", amrap: "Type.Amrap", emom: "Type.Emom" } as const;

/** Step 1 of a session started from a benchmark: Benchmarks.cshtml. */
function Catalogue() {
  const [filter, setFilter] = useState("");
  const groups = useData(readCatalogue);
  const typed = trim(filter).slice(0, BENCHMARK_FILTER_MAX_LENGTH);
  const kept = groups?.map(({ type, rows }) => ({ type, rows: rows.filter((r) => benchmarkRowMatches(r, filter)) }));
  const shown = kept?.reduce((sum, { rows }) => sum + rows.length, 0) ?? 0;
  const total = groups?.reduce((sum, { rows }) => sum + rows.length, 0) ?? 0;
  const count = shown === 0 ? "Bench.Filtered.Zero" : shown === 1 ? "Bench.Filtered.One" : "Bench.Filtered.Other";
  const clear = (
    <Button small look="ghost" onClick={() => setFilter("")}>
      {benchmarkTexts("Bench.Clear")}
    </Button>
  );
  return (
    <div className="stack">
      <ClassEyebrow>{benchmarkTexts("Bench.Step1")}</ClassEyebrow>
      <BackTitle href={BACK} title={benchmarkTexts("Bench.Title")} />
      <p className="muted">{benchmarkTexts("Bench.Intro")}</p>
      <SearchField label={benchmarkTexts("Bench.Filter.Label")} value={filter} onChange={setFilter} />
      {kept && (
        <>
          <p className="muted small num" role="status">
            {typed !== "" && (
              <>
                {benchmarkTexts(count, String(shown), String(total), typed)} {clear}
              </>
            )}
          </p>
          {shown === 0 && (
            <EmptyState picture="i-search" title={benchmarkTexts("Bench.NoMatch.Title")}>
              <p>{benchmarkTexts("Bench.NoMatch.Text", typed)}</p>
              <Button onClick={() => setFilter("")}>{benchmarkTexts("Bench.Clear")}</Button>
            </EmptyState>
          )}
          {kept.map(
            ({ type, rows }) =>
              rows.length > 0 && (
                <section key={type} className="stack-sm" aria-labelledby={`h-${type}`}>
                  <h2 id={`h-${type}`}>{partTexts(TYPES[type as keyof typeof TYPES])}</h2>
                  <List>
                    {rows.map((row) => (
                      <Row
                        key={row.key}
                        href={`#/sessions/benchmarks/${row.key}`}
                        title={row.name}
                        note={row.summary}
                        end={
                          <>
                            {row.latest !== null && <span className="muted small num bench-latest">{row.latest}</span>}
                            <Icon name="i-chevron" />
                          </>
                        }
                      />
                    ))}
                  </List>
                </section>
              ),
          )}
        </>
      )}
    </div>
  );
}

export default page("/sessions/benchmarks", Catalogue);

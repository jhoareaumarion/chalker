import { useId, useState } from "react";
import { catalogues } from "../../catalogues";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { ErrorMessage } from "../../components/ErrorMessage";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { useData } from "../../data/useData";
import { BACK, back } from "../../navigation";
import { page } from "../../page";
import type { BenchmarkLevel } from "../../rules/benchmark-catalogue";
import { BENCHMARK_CATALOGUE_LEVELS } from "../../rules/benchmark-catalogue-rules";
import { benchmarkCanMark, benchmarkMarkChoices } from "../../rules/benchmark-pages";
import { frenchDay } from "../../rules/french";
import { partTextBenchmarkName, partTextBenchmarkOf } from "../../rules/part-text";
import type { Database } from "../../storage/database";
import { sessions } from "../../storage/tables";
import { common, partTexts } from "../../texts/texts";
import { NoScreen } from "../NoScreen";
import { partWords } from "../sessions/words";
import { marked } from "./marked";
import { markPart } from "./markPart";
import { benchmarkTexts } from "./words";

const TYPES = { for_time: "Type.ForTime", amrap: "Type.Amrap", emom: "Type.Emom" } as const;

/** The part of a done session that can be marked; null when there is none at this position. */
async function readMarked(data: Database, sessionId: string, position: string) {
  const [session] = await data.all(sessions, "id = ?", sessionId);
  const part = session?.parts.find((p) => String(p.position) === position);
  if (!session || session.isPlanned || !part || !benchmarkCanMark(part)) return null;
  const attempt = partTextBenchmarkOf(partWords, part);
  return {
    position: part.position,
    type: part.type as keyof typeof TYPES,
    day: session.performedOn,
    key: attempt?.benchmark.key ?? null,
    level: attempt?.version.level ?? null,
  };
}

/** Which benchmark, and which version, a part was an attempt of: MarkBenchmark.cshtml. */
function Mark({ id, position }: { id: string; position: string }) {
  const read = useData(readMarked, id, position);
  const [level, setLevel] = useState<BenchmarkLevel | null>(null);
  const [key, setKey] = useState<string | null>(null);
  const [missing, setMissing] = useState(false);
  const [busy, setBusy] = useState(false);
  const name = useId();
  const error = useId();
  if (read === null) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Sessions")} />
        <NoScreen icon="i-sessions" />
      </div>
    );
  }
  if (!read) return null;
  const type = partTexts(TYPES[read.type]);
  const chosen = key ?? read.key;
  const version = level ?? read.level ?? "rx";
  const choices = benchmarkMarkChoices(catalogues.benchmarks, read.type, benchmarkTexts);

  async function submit(marking: number) {
    const benchmark = chosen === null ? undefined : catalogues.benchmarks.byKey.get(chosen);
    const prescribed = benchmark?.versions.find((v) => v.level === version);
    if (!benchmark || !prescribed) {
      setMissing(true);
      return;
    }
    setBusy(true);
    try {
      await markPart(id, marking, benchmark.key, version);
      marked.set({ sessionId: id, name: partTextBenchmarkName(partWords, benchmark, prescribed) });
      back();
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="stack">
      <BackTitle href={BACK} title={benchmarkTexts("Mark.Title")} />
      <p className="muted">{benchmarkTexts("Mark.For", type, frenchDay(read.day, benchmarkTexts("Mark.Date")))}</p>
      <SegmentedChoice<BenchmarkLevel>
        label={benchmarkTexts("Bench.Version")}
        hint={benchmarkTexts("Mark.Hint")}
        options={BENCHMARK_CATALOGUE_LEVELS.map(({ level: value }) => ({
          value,
          text: partTexts(`Benchmark.Level.${value}`),
        }))}
        value={version}
        onChange={setLevel}
      />
      <fieldset className="field stack-sm" aria-describedby={missing && !chosen ? error : undefined}>
        <legend className="label">{benchmarkTexts("Mark.Legend", type)}</legend>
        {missing && !chosen && <ErrorMessage id={error}>{benchmarkTexts("Mark.Missing")}</ErrorMessage>}
        <ul className="list">
          {choices.map((choice) => (
            <li key={choice.key}>
              <label className="check">
                <input type="radio" name={name} checked={chosen === choice.key} onChange={() => setKey(choice.key)} />{" "}
                <span>
                  <strong>{choice.name}</strong>
                  <br />
                  <span className="muted small">{choice.summary}</span>
                </span>
              </label>
            </li>
          ))}
        </ul>
      </fieldset>
      <ActionBar>
        <Button look="primary" icon="i-check" busy={busy} onClick={() => submit(read.position)}>
          {benchmarkTexts("Mark.Submit")}
        </Button>
      </ActionBar>
    </div>
  );
}

export default page("/sessions/:id/parts/:position/benchmark", Mark);

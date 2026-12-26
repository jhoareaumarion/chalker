import { useId, useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { athleteChooseSex } from "../../rules/athlete";
import type { BenchmarkLevel } from "../../rules/benchmark-catalogue";
import type { Sex } from "../../rules/sex";
import { save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes } from "../../storage/tables";
import { common, partTexts } from "../../texts/texts";
import { ClassEyebrow } from "../bookings/ClassEyebrow";
import { NoScreen } from "../NoScreen";
import { useAction } from "../prs/useAction";
import { readVersions } from "./readBenchmarks";
import { startBenchmark } from "./start";
import { benchmarkTexts } from "./words";

const TYPES = { for_time: "Type.ForTime", amrap: "Type.Amrap", emom: "Type.Emom" } as const;

/** After the link that ends the sentence. */
const END = ".";

/** Step 2: the version, and « Homme » or « Femme » while the athlete has not chosen: BenchmarkVersions.cshtml. */
function Versions({ benchmark: benchmarkKey }: { benchmark: string }) {
  const read = useData(readVersions, benchmarkKey, null);
  const [version, setVersion] = useState<BenchmarkLevel | null>(null);
  const [sex, setSex] = useState<Sex | null>(null);
  const [refused, setRefused] = useState(false);
  const { busy, run } = useAction();
  const name = useId();
  if (read === null) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Sessions")} />
        <NoScreen icon="i-sessions" />
      </div>
    );
  }
  if (!read) return null;
  const { benchmark, cards, selected, meta } = read;
  const chosen = version ?? selected;
  const loads = read.sex ?? sex;
  const type = partTexts(TYPES[benchmark.type as keyof typeof TYPES]);

  function go() {
    if (!loads) {
      setRefused(true);
      return;
    }
    run(async () => {
      // Asked here, the choice is kept as the athlete's: the one Profil shows.
      if (!read?.sex) {
        const data = await database();
        await data.write(save(athletes, athleteChooseSex(await data.athlete(), loads)));
      }
      await startBenchmark(benchmark, chosen, loads);
    });
  }

  return (
    <div className="stack">
      <ClassEyebrow>{benchmarkTexts("Bench.Step2")}</ClassEyebrow>
      <BackTitle href={BACK} title={benchmark.name} />
      <p className="muted">{meta === "" ? type : `${type} · ${meta}`}</p>
      {!read.sex && (
        <SegmentedChoice<Sex>
          label={benchmarkTexts("Sex.Label")}
          hint={benchmarkTexts("Sex.Hint")}
          error={refused && !sex ? benchmarkTexts("Bench.Loads.Required") : undefined}
          options={[
            { value: "men", text: benchmarkTexts("Sex.men") },
            { value: "women", text: benchmarkTexts("Sex.women") },
          ]}
          value={sex}
          onChange={setSex}
        />
      )}
      <fieldset className="field stack-sm">
        <legend className="label">{benchmarkTexts("Bench.Version")}</legend>
        <ul className="stack-sm">
          {cards.map((card) => (
            <li key={card.level} className="card">
              <label className="check">
                <input
                  type="radio"
                  name={name}
                  checked={card.level === chosen}
                  onChange={() => setVersion(card.level)}
                />{" "}
                <span>
                  <strong>{partTexts(`Benchmark.Level.${card.level}`)}</strong>
                  <br />
                  <span className="muted small">{loads ? card[loads] : card.plain}</span>
                  <br />
                  {card.best ? (
                    <span className="small num">{benchmarkTexts("Bench.Best", card.best.score, card.best.date)}</span>
                  ) : (
                    <span className="small muted">{benchmarkTexts("Bench.NotYet")}</span>
                  )}
                </span>
              </label>
            </li>
          ))}
        </ul>
      </fieldset>
      {read.sex && (
        <p className="muted small">
          {benchmarkTexts(`Bench.Loads.${read.sex}`)}{" "}
          <a className="text-link" href="#/profile">
            {benchmarkTexts("Bench.Profile")}
          </a>
          {END}
        </p>
      )}
      <ActionBar>
        <Button look="primary" icon="i-check" busy={busy} onClick={go}>
          {benchmarkTexts("Bench.Fill")}
        </Button>
      </ActionBar>
    </div>
  );
}

export default page("/sessions/benchmarks/:benchmark", Versions);

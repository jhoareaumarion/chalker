import { BackTitle } from "../../components/BackTitle";
import { FigurePictogram } from "../../components/FigurePictogram";
import { PickLink } from "../../components/PickLink";
import { Picks } from "../../components/Picks";
import { BACK } from "../../navigation";
import { page } from "../../page";
import stepsFr from "../../texts/steps.fr.json";
import { reader } from "../../texts/texts";
import { ENTRY } from "../entry/openEntry";

const texts = reader(stepsFr);

/** The benchmarks have no page yet (#1104). */
const BENCHMARKS: string | null = null;

/** « Nouvelle séance », a WOD: a benchmark, or one's own. */
function ChooseWod() {
  return (
    <div className="stack">
      <div className="stack-sm">
        <p className="eyebrow">{texts("ChooseWod.Eyebrow")}</p>
        <BackTitle href={BACK} title={texts("ChooseWod.Title")} />
      </div>
      <p className="muted">{texts("ChooseWod.Intro")}</p>
      <Picks>
        {BENCHMARKS && (
          <PickLink
            href={BENCHMARKS}
            name={texts("ChooseWod.Benchmark")}
            note={texts("ChooseWod.Benchmark.Hint")}
            picture={<FigurePictogram movement="Thruster" />}
          />
        )}
        <PickLink
          href={`#${ENTRY}`}
          name={texts("ChooseWod.Free")}
          note={texts("ChooseWod.Free.Hint")}
          picture={<FigurePictogram movement="Burpee" />}
        />
      </Picks>
    </div>
  );
}

export default page("/sessions/choose/wod", ChooseWod);

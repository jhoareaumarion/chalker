import { BackTitle } from "../../components/BackTitle";
import { FigurePictogram } from "../../components/FigurePictogram";
import { PickLink } from "../../components/PickLink";
import { Picks } from "../../components/Picks";
import { BACK } from "../../navigation";
import { page } from "../../page";
import stepsFr from "../../texts/steps.fr.json";
import { reader } from "../../texts/texts";
import { RENFO_ENTRY } from "../entry/openEntry";

const texts = reader(stepsFr);

/** « Nouvelle séance »: the kind of session. Not there yet: what the app proposes (M54). */
function Choose() {
  return (
    <div className="stack">
      <div className="stack-sm">
        <p className="eyebrow">{texts("New.Button")}</p>
        <BackTitle href={BACK} title={texts("Choose.Title")} />
      </div>
      <section className="stack-sm" aria-labelledby="own-h">
        <h2 id="own-h">{texts("Choose.Own")}</h2>
        <p className="muted">{texts("Choose.Own.Text")}</p>
        <Picks>
          <PickLink
            href="#/sessions/choose/wod"
            name={texts("Choose.Wod")}
            note={texts("Choose.Wod.Hint")}
            picture={<FigurePictogram movement="Wall ball" />}
          />
          <PickLink
            href={`#${RENFO_ENTRY}`}
            name={texts("Choose.Free")}
            note={texts("Choose.Free.Hint")}
            picture={<FigurePictogram movement="DB row" />}
          />
        </Picks>
      </section>
    </div>
  );
}

export default page("/sessions/choose", Choose);

import { BackTitle } from "../../components/BackTitle";
import { FigurePictogram } from "../../components/FigurePictogram";
import { PickLink } from "../../components/PickLink";
import { Picks } from "../../components/Picks";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { isOpenGym } from "../../rules/bookings";
import stepsFr from "../../texts/steps.fr.json";
import { reader } from "../../texts/texts";
import { ClassEyebrow } from "../bookings/ClassEyebrow";
import { usePreparing } from "../bookings/preparing";
import { RENFO_ENTRY } from "../entry/openEntry";
import { proposed } from "./proposed";

const texts = reader(stepsFr);

/** « Nouvelle séance »: the kind of session, what the athlete enters, then what Chalker prepares. */
function Choose() {
  const booked = usePreparing();
  // In an Open Gym the athlete chooses what they do: what Chalker prepares comes first.
  const first = booked !== null && isOpenGym(booked);
  const own = (
    <section key="own" className="stack-sm" aria-labelledby="own-h">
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
  );
  const made = proposed.length > 0 && (
    <section key="made" className="stack-sm" aria-labelledby="proposed-h">
      <h2 id="proposed-h">{texts("Choose.Made")}</h2>
      <p className="muted">{texts("Choose.Made.Text")}</p>
      <Picks>
        {proposed.map((kind) => (
          <PickLink key={kind.href} {...kind} />
        ))}
      </Picks>
    </section>
  );
  return (
    <div className="stack">
      <div className="stack-sm">
        <ClassEyebrow>{texts("New.Button")}</ClassEyebrow>
        <BackTitle href={BACK} title={texts("Choose.Title")} />
      </div>
      {first ? [made, own] : [own, made]}
    </div>
  );
}

export default page("/sessions/choose", Choose);

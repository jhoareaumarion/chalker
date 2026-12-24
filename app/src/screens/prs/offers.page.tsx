import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { LinkButton } from "../../components/LinkButton";
import { Score } from "../../components/Score";
import { TextLink } from "../../components/TextLink";
import { addAllOffers, addOffer, declineOffer, readOffers } from "../../data/records";
import { allMovements } from "../../data/shared";
import { useData } from "../../data/useData";
import { BACK, focusTitle } from "../../navigation";
import { page } from "../../page";
import type { AutomaticPrsOffer } from "../../rules/automatic-prs";
import { frenchDay, frenchNumber } from "../../rules/french";
import { prOffersInOrder } from "../../rules/pr-offers";
import type { Database } from "../../storage/database";
import { database } from "../../storage/storage";
import { recordTexts as texts } from "./recordTexts";
import { useAction } from "./useAction";

// « PR trouvés » (Prs/Offers.cshtml): the sets of older sessions that would have been recorded.

async function readLines(data: Database) {
  const movements = await allMovements(data);
  return prOffersInOrder(await readOffers(data)).map((offer) => ({
    offer,
    lift: movements.get(offer.set.movementId)?.name ?? "",
  }));
}

type Line = { offer: AutomaticPrsOffer; lift: string };

/** « Vendredi 4 décembre 2026 ». */
function heading(day: string) {
  const text = frenchDay(day, "dddd d MMMM yyyy");
  return text.charAt(0).toUpperCase() + text.slice(1);
}

function Offers() {
  const lines = useData(readLines);
  const { busy, run } = useAction();
  // The button pressed goes with its line: the focus returns to the title, as when the site loads the page again.
  const act = (action: (data: Database) => Promise<void>) =>
    run(async () => {
      await action(await database());
      focusTitle();
    });
  const days = [...new Set(lines?.map((line) => line.offer.session.performedOn))];
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Offers.Title")} />
      {lines?.length === 0 && (
        <>
          <p className="muted">{texts("Offers.Empty")}</p>
          <LinkButton look="primary" block href="#/prs">
            {texts("Offers.ToBoard")}
          </LinkButton>
        </>
      )}
      {lines && lines.length > 0 && (
        <>
          <p className="muted">{texts("Offers.Intro")}</p>
          <Button look="primary" block icon="i-plus" disabled={busy} onClick={() => act(addAllOffers)}>
            {texts("Offers.AddAll", String(lines.length))}
          </Button>
          {days.map((day) => (
            <section key={day} className="stack">
              <h2 className="eyebrow">{heading(day)}</h2>
              <ul className="stack-sm">
                {lines
                  .filter((line) => line.offer.session.performedOn === day)
                  .map((line) => (
                    <Offer key={line.offer.set.id} {...line} busy={busy} act={act} />
                  ))}
              </ul>
            </section>
          ))}
        </>
      )}
    </div>
  );
}

function Offer({
  offer: { session, set, prAtDate },
  lift,
  busy,
  act,
}: Line & { busy: boolean; act: (action: (data: Database) => Promise<void>) => void }) {
  return (
    <li className="card stack-sm">
      <div className="lift-head">
        <h3 className="item-title">{texts("Offers.Lift", lift, String(set.reps))}</h3>
        {prAtDate && <p className="lift-max">{texts("Offers.PrAtDate", frenchNumber(prAtDate, "0.##"))}</p>}
      </div>
      <Score unit={texts("Unit.Kg")}>{frenchNumber(set.loadKg, "0.##")}</Score>
      <p className="small">
        <TextLink href={`#/sessions/${session.id}`}>{texts("Offers.Session")}</TextLink>
      </p>
      <ButtonRow>
        <Button icon="i-plus" disabled={busy} onClick={() => act((data) => addOffer(data, set.id))}>
          {texts("Offers.Add")}
        </Button>
        <Button look="ghost" disabled={busy} onClick={() => act((data) => declineOffer(data, set.id))}>
          {texts("Offers.Decline")}
        </Button>
      </ButtonRow>
    </li>
  );
}

export default page("/records/offers", Offers);

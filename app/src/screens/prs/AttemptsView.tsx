import { useId } from "react";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { LinkButton } from "../../components/LinkButton";
import { PrTryCounts } from "../../components/PrTryCounts";
import { PrTryLine } from "../../components/PrTryLine";
import { BACK } from "../../navigation";
import { frenchDay, frenchNumber } from "../../rules/french";
import type { PrAttemptsCard, PrAttemptsPage, PrRetestCard } from "../../rules/pr-attempts-page";
import { prToAttemptGain } from "../../rules/prs-to-attempt";
import { texts as homeTexts } from "../home/texts";
import { prChoiceAddress } from "../plan/addresses";
import { recordTexts } from "./recordTexts";
import { amount, load, repsName, sourceText, texts } from "./words";

// « PR à tenter » (Prs/Attempts.cshtml). « Prévoir » and « Retester » plan a session, « Ignorer » hides the lift.

interface Ignore {
  onIgnore?: ((liftId: string) => void) | undefined;
  busy?: boolean | undefined;
}

function Card({ liftId, name, attempts, best, source, planned, onIgnore, busy }: PrAttemptsCard & Ignore) {
  const text = sourceText(source);
  return (
    <PrTryLine
      lift={name}
      href={`#/lifts/${liftId}`}
      // The abbreviated month may end with a dot: one full stop, not two.
      source={text.endsWith(".") ? text : `${text}.`}
      sourceHref={`#/sessions/${source.sessionId}`}
      actions={
        <>
          {planned ? (
            <LinkButton small icon="i-check" href={`#/sessions/${planned.id}`}>
              {homeTexts(
                "Progression.Force.Planned",
                frenchDay(planned.performedOn, homeTexts("Progression.Force.PlannedDate")),
              )}
            </LinkButton>
          ) : (
            <LinkButton
              small
              icon="i-trophy"
              href={`#${prChoiceAddress(liftId, best.reps)}`}
              name={homeTexts("Progression.Force.Plan.Label", name)}
            >
              {homeTexts("Progression.Force.Plan")}
            </LinkButton>
          )}
          {onIgnore && (
            <Button
              small
              look="ghost"
              disabled={busy}
              name={texts("Try.Page.IgnoreLabel", name)}
              onClick={() => onIgnore(liftId)}
            >
              {recordTexts("Try.Ignore")}
            </Button>
          )}
        </>
      }
    >
      <PrTryCounts
        tries={attempts.map((attempt) => ({
          reps: repsName(attempt.reps),
          record: load(attempt.prKg),
          estimate: load(attempt.estimateKg),
          gain: texts("Try.Gain", frenchNumber(prToAttemptGain(attempt).times(100), "0")),
        }))}
      />
    </PrTryLine>
  );
}

function Retest({ liftId, name, reps, loadKg, months }: PrRetestCard) {
  return (
    <PrTryLine
      lift={name}
      href={`#/lifts/${liftId}`}
      source={texts("Try.Page.Retest.Age", String(months))}
      actions={
        <LinkButton
          small
          icon="i-trophy"
          href={`#${prChoiceAddress(liftId, reps)}`}
          name={homeTexts("Progression.Force.Retest.Label", repsName(reps), name)}
        >
          {homeTexts("Progression.Force.Retest")}
        </LinkButton>
      }
    >
      <span className="num">{texts("Try.Page.Retest.Pr", repsName(reps), amount(loadKg))}</span>
    </PrTryLine>
  );
}

export function AttemptsView({ cards, retests, onIgnore, busy }: PrAttemptsPage & Ignore) {
  const toTry = useId();
  const toRetest = useId();
  return (
    <div className="stack-lg">
      <BackTitle href={BACK} title={texts("Try.Title")} />
      <div className="stack-lg">
        {cards.length > 0 && (
          <section className="stack-sm" aria-labelledby={toTry}>
            <h2 id={toTry} className="visually-hidden">
              {texts("Try.Title")}
            </h2>
            <p className="muted small">{texts("Try.Page.Intro")}</p>
            <ul className="stack-sm">
              {cards.map((card) => (
                <Card key={card.liftId} {...card} onIgnore={onIgnore} busy={busy} />
              ))}
            </ul>
          </section>
        )}
        {retests.length > 0 && (
          <section className="stack-sm" aria-labelledby={toRetest}>
            <div className="title-row">
              <h2 id={toRetest}>{texts("Try.Page.Retest.Title")}</h2>
            </div>
            <p className="muted small">{texts("Try.Page.Retest.Intro")}</p>
            <ul className="stack-sm">
              {retests.map((retest) => (
                <Retest key={`${retest.liftId}:${retest.reps}`} {...retest} />
              ))}
            </ul>
          </section>
        )}
      </div>
    </div>
  );
}

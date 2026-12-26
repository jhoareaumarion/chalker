import type { ReactNode } from "react";
import { AdviceDone } from "../../components/AdviceDone";
import { AdviceFinding } from "../../components/AdviceFinding";
import { AdviceNote } from "../../components/AdviceNote";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { SessionAdvice } from "../../components/SessionAdvice";
import type { Movements } from "../../rules/movement";
import type { LastNight, NightReading, NightSuggestion, NightWait } from "../../rules/night-bands";
import { nightMiniBars } from "../../rules/night-mini";
import {
  type NightPrepReason,
  nightPrepFindings,
  nightPrepGap,
  nightPrepMs,
  nightPrepPlace,
  nightPrepReason,
} from "../../rules/night-prep";
import type { RunAdjustment } from "../../rules/run-model";
import { SESSION_ADJUSTMENT_RECOVERY_MINUTES, SESSION_ADJUSTMENT_SHARE } from "../../rules/session-adjustment";
import type { ToKnow } from "../../rules/to-know";
import { watchSource } from "../../rules/watch-texts";
import { BandChart, BarsChart, clockText } from "./NightCharts";
import { ToKnowFindings } from "./ToKnowFindings";
import { hoursText, texts } from "./words";

const SHARE = String(SESSION_ADJUSTMENT_SHARE.times(100).toInteger());

/** The words of the site for each suggestion: `Prep.Head.Lighten`. */
export const KINDS = { none: "None", lighten: "Lighten", recover: "Recover", lightenWod: "LightenWod" } as const;

const PLACES = { far: "Far", below: "Below", within: "Within", above: "Above" } as const;

const REASONS: Readonly<Record<NightPrepReason, Parameters<typeof texts>[0]>> = {
  recover: "Prep.Reason.Recover",
  lighten: "Prep.Reason.Lighten",
  lightenShort: "Prep.Reason.LightenShort",
  lightenWod: "Prep.Reason.LightenWod",
  noneAbove: "Prep.Reason.None.Above",
  noneWithin: "Prep.Reason.None.Within",
  noneAboveNoSleep: "Prep.Reason.None.AboveNoSleep",
  noneWithinNoSleep: "Prep.Reason.None.WithinNoSleep",
};

export interface PrepProps {
  nights: NightReading | null;
  wait: NightWait | null;
  applied: RunAdjustment | null;
  /** Null once the run is begun: it keeps its plan. */
  onCancel: (() => void) | null;
  /** « À savoir », of a run that is not begun. */
  findings: readonly ToKnow[];
  /** The short nights of the last 4, last night included, when « Pourquoi » says it was short; null else. */
  shortNights: number | null;
  movements: Movements;
}

/** « Avant ta séance » (_Prep.cshtml): what the nights say before a session of today, and « À savoir » (ADR 0070). */
export function Prep({ nights, wait, applied, onCancel, findings, shortNights, movements }: PrepProps) {
  const waits = wait && (wait.nights === 1 ? texts("Prep.Few.One") : texts("Prep.Few.Other", String(wait.nights)));
  if (!nights && !applied && findings.length === 0) {
    if (!wait || !waits || !onCancel) return null;
    return (
      <AdviceNote alone source={watchSource(wait.provider, null)}>
        {waits}
      </AdviceNote>
    );
  }
  const suggestion: NightSuggestion = nights?.suggestion ?? "none";
  const suggests = !applied && suggestion !== "none";
  // A run that is begun without an adjustment has nothing more to choose.
  if (!applied && !onCancel) return null;
  const count = String(findings.length);
  const one = findings.length === 1;
  let reason = nights ? texts(REASONS[nightPrepReason(nights)]) : undefined;
  // A card without a suggestion opens for its findings, and says how many there are.
  const told = !applied && !suggests && findings.length > 0;
  if (told) {
    if (reason) reason = one ? texts("Prep.Also.One", reason) : texts("Prep.Also.Other", reason, count);
    else reason = one ? texts("Prep.Unusual.One") : texts("Prep.Unusual.Other", count);
  }
  const provider = nights?.provider ?? wait?.provider;
  return (
    <SessionAdvice
      key={applied}
      lighter={suggests}
      unconcluded={!nights && !applied}
      open={!applied && findings.length > 0}
      title={
        applied
          ? texts(`Prep.Headed.${KINDS[applied]}`)
          : nights
            ? texts(`Prep.Head.${KINDS[suggestion]}`)
            : texts("Prep.ToKnow")
      }
      {...(reason && { reason })}
      {...(provider && { source: watchSource(provider, null) })}
    >
      {nights && <Findings reading={nights} shortNights={shortNights} />}
      {findings.length > 0 && (
        <>
          {(nights || applied) && <Section>{texts("Prep.ToKnow")}</Section>}
          <ToKnowFindings findings={findings} movements={movements} />
        </>
      )}
      {applied && (
        <>
          <Section>{texts("Prep.Section.Changed")}</Section>
          <AdviceDone>
            {texts(`Prep.Why.Done.${KINDS[applied]}`, SHARE, String(SESSION_ADJUSTMENT_RECOVERY_MINUTES))}
          </AdviceDone>
          {onCancel && (
            <ButtonRow>
              <Button small icon="i-x" onClick={onCancel}>
                {texts("Prep.Cancel")}
              </Button>
            </ButtonRow>
          )}
        </>
      )}
      {suggests && (
        <>
          <Section>{texts("Prep.Section.Does")}</Section>
          <p>{texts(`Prep.Does.${KINDS[suggestion]}`, SHARE)}</p>
        </>
      )}
      {nights ? (
        <AdviceNote>{texts("Prep.Note")}</AdviceNote>
      ) : (
        findings.length > 0 && <AdviceNote>{waits ?? texts("Prep.ToKnow.Note")}</AdviceNote>
      )}
    </SessionAdvice>
  );
}

const Section = ({ children }: { children: ReactNode }) => <h3 className="prep-section">{children}</h3>;

function Findings({ reading, shortNights }: { reading: NightReading; shortNights: number | null }) {
  const { rmssd, sleep } = reading;
  return (
    <>
      <Section>{texts("Prep.Section.Why")}</Section>
      <ul className="prep-findings">
        {nightPrepFindings(reading).map(({ measure, isDown, place }) => {
          if (measure === "sleep") {
            return (
              sleep && (
                <Sleep
                  key={measure}
                  night={sleep}
                  drives={isDown}
                  isShort={place === "short"}
                  shortNights={shortNights}
                />
              )
            );
          }
          const [value, low, high] = [rmssd.value, rmssd.low, rmssd.high].map((ms) => String(nightPrepMs(ms))) as [
            string,
            string,
            string,
          ];
          const where = PLACES[nightPrepPlace(rmssd)];
          return (
            <AdviceFinding
              key={measure}
              measure="nights"
              drives={isDown}
              unusual={place !== "within"}
              title={texts(`Prep.Finding.Rmssd.${where}`)}
              facts={[
                texts("Prep.Rmssd.Figures", value, nightPrepGap(rmssd.gap)),
                texts("Prep.Rmssd.Usual", low, high),
              ]}
            >
              <BandChart
                band={rmssd}
                name={texts("Prep.Rmssd.Aria", value, texts(`Prep.Status.${where}`), low, high)}
              />
            </AdviceFinding>
          );
        })}
      </ul>
    </>
  );
}

function Sleep({
  night,
  drives,
  isShort,
  shortNights,
}: {
  night: LastNight;
  drives: boolean;
  isShort: boolean;
  shortNights: number | null;
}) {
  const { week, seconds, usualSeconds, usualBed, usualWake } = night;
  const place = isShort ? "Short" : "Within";
  const last = week.at(-1);
  const others = week
    .slice(0, -1)
    .map((span) =>
      span ? texts("Prep.Night.Span", clockText(span.bed), clockText(span.wake)) : texts("Prep.Night.None"),
    )
    .join(", ");
  const name = texts(
    "Prep.Sleep.Aria",
    hoursText(seconds),
    texts(`Prep.Status.${place}`),
    last ? clockText(last.bed) : "",
    last ? clockText(last.wake) : "",
    hoursText(usualSeconds),
    clockText(usualBed),
    clockText(usualWake),
    others,
  );
  return (
    <AdviceFinding
      measure="sleep"
      drives={drives}
      unusual={isShort}
      title={texts(`Prep.Finding.Sleep.${place}`)}
      facts={[
        texts("Prep.Sleep.Figures", hoursText(seconds), hoursText(usualSeconds)),
        ...(shortNights === null ? [] : [texts("Prep.Sleep.ShortNights", String(shortNights))]),
      ]}
    >
      <BarsChart bars={nightMiniBars(night)} name={name} />
      <span className="prep-legend" aria-hidden="true">
        <span className="prep-legend-item">
          <span className="prep-swatch" />
          {texts("Prep.Sleep.Legend", clockText(usualBed), clockText(usualWake))}
        </span>
      </span>
    </AdviceFinding>
  );
}

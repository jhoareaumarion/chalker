import { Gauge } from "../../components/Gauge";
import { KpiTile } from "../../components/KpiTile";
import { LinkButton } from "../../components/LinkButton";
import { TitleRow } from "../../components/TitleRow";
import { type Forme, formePlace } from "../../rules/forme";
import { regularityMet, regularityTargetReached } from "../../rules/regularity";
import { trendChartsGap, trendChartsWhole } from "../../rules/trend-charts";
import { trendsPageHours } from "../../rules/trend-queries";
import { loadTrendCurrent, loadTrendGap, nightsWeekMeanSeconds } from "../../rules/trends";
import { LoadSpark, RmssdSpark, SleepSpark } from "./FormeSpark";
import { texts } from "./texts";

/** « Forme »: whether I am in a state to train now, four tiles; two without a watch app. */
export function HomeForme({ forme }: { forme: Forme }) {
  const source = sourceOf(forme.providers);
  const title = <h2 id="h-forme">{texts("Forme.Title")}</h2>;
  return (
    <section className="stack-sm" aria-labelledby="h-forme">
      <TitleRow
        actions={
          <LinkButton small href="#/trends">
            {texts("Forme.All")}
          </LinkButton>
        }
      >
        {source ? (
          <div className="row-main">
            {title}
            <p className="muted small data-source">{source}</p>
          </div>
        ) : (
          title
        )}
      </TitleRow>
      <ul className="kpi-grid">
        <Sessions forme={forme} />
        <Load forme={forme} />
        {forme.watch && <Rmssd forme={forme} />}
        {forme.watch && <Sleep forme={forme} />}
      </ul>
    </section>
  );
}

/** « Polar », « Polar et Garmin »; null when they come from no watch. */
export function sourceOf(providers: readonly string[]): string | null {
  const [first, second] = (["polar", "garmin"] as const)
    .filter((key) => providers.includes(key))
    .map((key) => texts(`Watch.${key}`));
  if (!first) return null;
  return second ? texts("Watch.And", first, second) : first;
}

/** This week's count against the target, the last complete weeks as cells. */
function Sessions({ forme: { regularity } }: { forme: Forme }) {
  const weeks = regularity.weeks.length;
  const met = String(regularityMet(regularity));
  const count = String(regularity.thisWeek);
  const reached = regularityTargetReached(regularity);
  const target = regularity.target === null ? null : String(regularity.target);
  let name: string;
  if (target !== null) {
    const words = reached ? texts("Forme.Sessions.Aria.Reached") : "";
    name =
      weeks > 0
        ? texts("Forme.Sessions.Aria.Target", count, target, words, met, String(weeks))
        : texts("Forme.Sessions.Aria.TargetFirst", count, target, words);
  } else {
    name =
      weeks > 0
        ? texts("Forme.Sessions.Aria.Count", count, met, String(weeks))
        : texts("Forme.Sessions.Aria.CountFirst", count);
  }
  const held = weeks > 0 ? texts("Forme.Sessions.Held", met, String(weeks)) : texts("Forme.Sessions.First");
  return (
    <KpiTile
      href="#/profile/target"
      label={texts("Forme.Sessions")}
      name={name}
      value={target === null ? count : texts("Forme.Sessions.Ratio", count, target)}
      {...(reached && { reached: texts("Forme.Sessions.Reached") })}
      note={target === null ? texts("Forme.Sessions.Set") : held}
    >
      {weeks > 0 && <Gauge look="weeks" cells={regularity.weeks.map((kept) => (kept ? "done" : "empty"))} />}
    </KpiTile>
  );
}

/** The last 7 days against the mean of the 4 blocks before. */
function Load({ forme: { load } }: { forme: Forme }) {
  const label = texts("Forme.Load");
  if (!load.blocks.some((block) => block.load > 0)) {
    const why = texts("Forme.Load.None");
    return (
      <KpiTile
        href="#/trends/charge"
        label={label}
        name={texts("Forme.NoValue.Aria", label, why)}
        value={texts("Forme.NoValue")}
        note={why}
        measure="load"
      />
    );
  }
  const current = trendChartsWhole(loadTrendCurrent(load).load);
  const gap = loadTrendGap(load);
  return (
    <KpiTile
      href="#/trends/charge"
      label={label}
      name={
        gap !== null && load.mean !== null
          ? texts("Forme.Load.Aria", current, trendChartsGap(gap), trendChartsWhole(load.mean))
          : texts("Forme.Load.Aria.NoMean", current)
      }
      value={current}
      unit={texts("Load.Unit")}
      note={gap !== null ? texts("Forme.Load.Gap", trendChartsGap(gap)) : texts("Forme.Load.NoMean")}
      measure="load"
    >
      <LoadSpark trend={load} />
    </KpiTile>
  );
}

const places = { under: "Forme.Rmssd.Under", in: "Forme.Rmssd.In", over: "Forme.Rmssd.Over" } as const;

/** Where the mean of the last 7 nights sits in the usual values. */
function Rmssd({ forme: { reading, nights, wait } }: { forme: Forme }) {
  const label = texts("Forme.Rmssd");
  if (reading && nights) {
    const band = reading.rmssd;
    const where = texts(places[formePlace(band)]);
    const gap = trendChartsGap(band.gap);
    return (
      <KpiTile
        href="#/trends/nuits"
        label={label}
        name={texts("Forme.Rmssd.Aria", gap, where)}
        value={gap}
        note={where}
        measure="nights"
      >
        <RmssdSpark week={nights} usual={band} />
      </KpiTile>
    );
  }
  const why = wait
    ? texts(wait.nights === 1 ? "Forme.Rmssd.Wait.One" : "Forme.Rmssd.Wait.Many", String(wait.nights))
    : texts("Forme.Rmssd.NoNight");
  return (
    <KpiTile
      href="#/trends"
      label={label}
      name={texts("Forme.NoValue.Aria", label, why)}
      value={texts("Forme.NoValue")}
      note={why}
      measure="nights"
    />
  );
}

/** The mean duration of the last 7 nights. */
function Sleep({ forme: { nights } }: { forme: Forme }) {
  const label = texts("Forme.Sleep");
  const mean = nights ? nightsWeekMeanSeconds(nights) : null;
  if (!nights || mean === null) {
    const why = texts("Forme.Sleep.Few");
    return (
      <KpiTile
        href="#/trends"
        label={label}
        name={texts("Forme.NoValue.Aria", label, why)}
        value={texts("Forme.NoValue")}
        note={why}
        measure="sleep"
      />
    );
  }
  const figure = hoursText(mean);
  return (
    <KpiTile
      href="#/trends/sommeil"
      label={label}
      name={
        nights.usualSeconds !== null
          ? texts("Forme.Sleep.Aria", figure, hoursText(nights.usualSeconds))
          : texts("Forme.Sleep.Aria.NoUsual", figure)
      }
      value={figure}
      note={texts("Forme.Sleep.Mean")}
      measure="sleep"
    >
      <SleepSpark week={nights} />
    </KpiTile>
  );
}

function hoursText(seconds: number) {
  const { hours, minutes } = trendsPageHours(seconds);
  return texts("Forme.Sleep.Value", String(hours), String(minutes).padStart(2, "0"));
}

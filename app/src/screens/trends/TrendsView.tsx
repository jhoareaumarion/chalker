import { Fragment, type ReactNode, useEffect, useRef } from "react";
import { AnchorBar } from "../../components/AnchorBar";
import { BackTitle } from "../../components/BackTitle";
import { BACK } from "../../navigation";
import type { Day } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import { trendChartsGap, trendChartsWhole } from "../../rules/trend-charts";
import {
  type TrendsPage,
  trendsPageClock,
  trendsPageHours,
  trendsPageIsLastWeek,
  trendsPageRange,
  trendsPageSources,
  trendsPageSpread,
} from "../../rules/trend-queries";
import { loadTrendCurrent, loadTrendGap, type NightGaps, type SleepWeek } from "../../rules/trends";
import { sourceOf } from "../home/HomeForme";
import { LoadBarsChart, NightGapsChart, trendsDate } from "./TrendCharts";
import { texts } from "./words";

/** What « Tendances » shows: the load, and with a watch app the nights and the sleep. */
export type Trends = TrendsPage & { readonly today: Day };

/** `section`: « charge », « nuits » or « sommeil », the one that a tile of « Forme » leads to. */
export function TrendsView({ trends, section }: { trends: Trends; section?: string | undefined }) {
  // Once: back to a page that is still open leaves it where it was.
  const reached = useRef(false);
  useEffect(() => {
    if (reached.current || !section) return;
    reached.current = true;
    document.getElementById(section)?.scrollIntoView();
  }, [section]);
  const sources = trendsPageSources(trends);
  const sleep = trends.sleep[0];
  const sections = [
    { id: "charge", text: texts("Trends.Section.Load") },
    ...(trends.nights ? [{ id: "nuits", text: texts("Trends.Section.Nights") }] : []),
    ...(sleep ? [{ id: "sommeil", text: texts("Trends.Section.Sleep") }] : []),
  ];
  return (
    <div className="stack trends">
      <BackTitle
        href={BACK}
        backName={texts("Trends.Back")}
        title={texts("Trends.Title")}
        source={sourceOf(sources.all) ?? undefined}
      />
      {sections.length > 1 && <AnchorBar name={texts("Trends.Sections")} sections={sections} />}
      <Load trends={trends} source={sourceOf(sources.load)} />
      {trends.nights && <Nights nights={trends.nights} trends={trends} source={sourceOf(sources.nights)} />}
      {sleep && <Sleep last={sleep} weeks={trends.sleep} today={trends.today} source={sourceOf(sources.sleep)} />}
    </div>
  );
}

interface SectionProps {
  id: string;
  title: string;
  source: string | null;
  children: ReactNode;
}

function Section({ id, title, source, children }: SectionProps) {
  return (
    <section className="card stack-sm anchor-target" id={id} aria-labelledby={`${id}-h`}>
      <h2 className="part-label" id={`${id}-h`}>
        <span className="part-kind">{title}</span>
        {source && (
          <>
            {" "}
            <span className="muted small data-source">{source}</span>
          </>
        )}
      </h2>
      {children}
    </section>
  );
}

function Figure({ term, value, unit, hint }: { term: string; value: string; unit?: string; hint?: string }) {
  return (
    <div>
      <dt>{term}</dt>
      <dd>
        <span className="watch-big num">{value}</span>
        {unit}
      </dd>
      {hint && <dd className="hint">{hint}</dd>}
    </div>
  );
}

/** « lun. 21 » and « dim. 27 déc. » from a first day, the month on it too when it differs. */
function range(first: Day): [string, string] {
  const { last, sameMonth } = trendsPageRange(first);
  return [frenchDay(first, sameMonth ? "ddd d" : "ddd d MMM"), frenchDay(last, "ddd d MMM")];
}

function Load({ trends: { load }, source }: { trends: Trends; source: string | null }) {
  const block = loadTrendCurrent(load);
  const gap = loadTrendGap(load);
  return (
    <Section id="charge" title={texts("Trends.Load.Title")} source={source}>
      <p className="muted small">{texts("Trends.Last7", ...range(block.start))}</p>
      <dl className="watch-figures">
        <Figure term={texts("Trends.Load")} value={trendChartsWhole(block.load)} unit={texts("Effort.Load.Unit")} />
        {block.cardioDose !== null && (
          <Figure
            term={texts("Trends.Dose")}
            value={trendChartsWhole(block.cardioDose)}
            hint={texts("Trends.Dose.Hint")}
          />
        )}
      </dl>
      {gap !== null && load.mean !== null ? (
        <p>
          <strong>{trendChartsGap(gap)}</strong> {texts("Trends.Gap", trendChartsWhole(load.mean))}
        </p>
      ) : (
        load.mean === null && <p>{texts("Trends.NoMean")}</p>
      )}
      {block.unloaded > 0 && (
        <p className="muted small">
          {block.unloaded === 1 ? texts("Trends.Unloaded.One") : texts("Trends.Unloaded.Many", String(block.unloaded))}
        </p>
      )}
      {load.blocks.some((week) => week.load > 0) ? (
        <>
          <LoadBarsChart trend={load} />
          <ul className="lc-legend">
            <li>
              <BarKey />
              {texts("Trends.Legend.Week")}
            </li>
            <li>
              <BarKey kind="tr-bar-now" />
              {texts("Trends.Legend.Now")}
            </li>
            {load.mean !== null && (
              <li>
                <LineKey className="tr-mean" />
                {texts("Trends.Legend.Mean")}
              </li>
            )}
          </ul>
        </>
      ) : (
        <p className="muted">{texts("Trends.NoLoad")}</p>
      )}
      <p className="hint">{texts("Trends.Load.Hint")}</p>
    </Section>
  );
}

function Nights({ nights, trends, source }: { nights: readonly NightGaps[]; trends: Trends; source: string | null }) {
  const today = nights.at(-1);
  if (today?.rmssd == null) return null;
  return (
    <Section id="nuits" title={texts("Trends.Nights.Title")} source={source}>
      <dl className="watch-figures">
        <Figure
          term={texts("Trends.Nights.Rmssd")}
          value={trendChartsGap(today.rmssd)}
          hint={texts("Trends.Nights.Over")}
        />
        {today.heartRate !== null && (
          <Figure
            term={texts("Trends.Nights.HeartRate")}
            value={trendChartsGap(today.heartRate)}
            hint={texts("Trends.Nights.Over")}
          />
        )}
      </dl>
      <p className="muted small">{texts("Trends.Nights.Note")}</p>
      <NightGapsChart points={nights} trend={trends.load} />
      <ul className="lc-legend">
        <li>
          <LineKey className="lc-line" />
          {texts("Trends.Nights.Rmssd")}
        </li>
        {nights.some((point) => point.heartRate !== null) && (
          <li>
            <LineKey className="lc-line lc-line-open" />
            {texts("Trends.Nights.HeartRate")}
          </li>
        )}
        <li>
          <BarKey kind="tr-bar-faint" />
          {texts("Trends.Legend.Load")}
        </li>
      </ul>
    </Section>
  );
}

function BarKey({ kind }: { kind?: string }) {
  return (
    <svg className="lc-key" viewBox="0 0 16 16" aria-hidden="true" focusable="false">
      <rect className={kind ? `tr-bar ${kind}` : "tr-bar"} x="3" y="3" width="10" height="12" rx="2" />
    </svg>
  );
}

function LineKey({ className }: { className: string }) {
  return (
    <svg className="lc-key" viewBox="0 0 16 16" aria-hidden="true" focusable="false">
      <path className={className} d="M1 8H15" />
    </svg>
  );
}

function hours(seconds: number) {
  const { hours, minutes } = trendsPageHours(seconds);
  return texts("Prep.Hours", String(hours), String(minutes).padStart(2, "0"));
}

function spread(value: number) {
  const { hours, minutes } = trendsPageSpread(value);
  return hours === 0
    ? texts("Trends.Sleep.Spread.Minutes", String(minutes))
    : texts("Trends.Sleep.Spread.Hours", String(hours), String(minutes).padStart(2, "0"));
}

interface SleepProps {
  last: SleepWeek;
  weeks: readonly SleepWeek[];
  today: Day;
  source: string | null;
}

function Sleep({ last, weeks, today, source }: SleepProps) {
  const said = trendsPageIsLastWeek(last.monday, today) ? "Trends.Sleep.LastWeek" : "Trends.Sleep.Week";
  return (
    <Section id="sommeil" title={texts("Trends.Sleep.Title")} source={source}>
      <p className="muted small">{texts(said, ...range(last.monday))}</p>
      <dl className="watch-figures">
        <Figure term={texts("Trends.Sleep.Mean")} value={hours(last.meanSeconds)} />
        <Figure
          term={texts("Trends.Sleep.Bedtime")}
          value={spread(last.spreadMinutes)}
          hint={texts("Trends.Sleep.Around", trendsPageClock(last.bedtimeMinutes))}
        />
      </dl>
      <p className="muted small">{texts("Trends.Sleep.Weeks")}</p>
      <dl className="dl tr-weeks">
        {weeks.map((week) => (
          <Fragment key={week.monday}>
            <dt>{texts("Trends.Sleep.WeekName", trendsDate(week.monday))}</dt>
            <dd className="num">{texts("Trends.Sleep.Row", hours(week.meanSeconds), spread(week.spreadMinutes))}</dd>
          </Fragment>
        ))}
      </dl>
      <p className="hint">{texts("Trends.Sleep.Hint")}</p>
    </Section>
  );
}

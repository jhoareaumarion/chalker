import { useId } from "react";
import { EmptyState } from "../../components/EmptyState";
import { LiftPictogram } from "../../components/LiftPictogram";
import { RatioSeries } from "../../components/RatioSeries";
import type { ProgressPage } from "../../rules/progress-page";
import { SectionTabs } from "./SectionTabs";
import { WeightCard } from "./WeightCard";
import { load, ratioText, repsName, shortDay, texts, weight } from "./words";

// « Progrès » (Prs/Progress.cshtml): the records as multiples of the weight of their day.

function Lift({ movementId, name, series }: ProgressPage["cards"][number]) {
  const id = useId();
  return (
    <section className="card stack-sm" aria-labelledby={id}>
      <h2 className="item-title item-title-split item-title-picto" id={id}>
        <LiftPictogram lift={name} />
        <a href={`#/lifts/${movementId}`}>{name}</a>
      </h2>
      {series.map(({ reps, lines }) => (
        <RatioSeries
          key={reps}
          level={3}
          name={repsName(reps)}
          records={lines.map(({ record, weightKg, ratio }) => ({
            record: `${shortDay(record.performedOn)} · ${load(record.loadKg)}`,
            ratio: ratioText(ratio),
            weight: texts("Ratio.Weight", weight(weightKg)),
          }))}
        />
      ))}
    </section>
  );
}

export function ProgressView({ cards, days, curve }: ProgressPage) {
  return (
    <div className="stack">
      <h1>{texts("Board.Title")}</h1>
      <SectionTabs current="/prs/progress" showsProgress />
      {cards.length === 0 ? (
        <EmptyState picture="i-prs" title={texts("Progress.Empty.Title")}>
          <p>{texts("Progress.Empty.Text")}</p>
        </EmptyState>
      ) : (
        <>
          <p className="muted small">{texts("Progress.Intro")}</p>
          {cards.map((card) => (
            <Lift key={card.movementId} {...card} />
          ))}
          <WeightCard
            curve={curve}
            points={days.map(({ day, kg }) => ({
              day,
              kg,
              title: texts("Weight.Chart.Day", shortDay(day), weight(kg)),
            }))}
            description="Weight.Chart.Description.Progress"
            note={texts("Weight.Chart.Note.Days")}
          />
        </>
      )}
    </div>
  );
}

import { useId } from "react";
import { WeightChart, type WeightChartProps } from "../../components/WeightChart";
import { weightChartSummary } from "../../rules/weight-chart";
import { shortDay, texts, weight } from "./words";

interface WeightCardProps extends Pick<WeightChartProps, "curve" | "points"> {
  /** The sentence of the chart: under the records of a lift, or of « Progrès », which also says where it goes. */
  description: "Weight.Chart.Description" | "Weight.Chart.Description.Progress";
  note: string;
}

/** The chart of the weight under records, with its title and what it shows. */
export function WeightCard({ curve, points, description, note }: WeightCardProps) {
  const id = useId();
  const summary = weightChartSummary(curve);
  if (!summary) return null;
  const { from, to, lowest, highest, first, last } = summary;
  const slots = [shortDay(from), shortDay(to), weight(lowest), weight(highest)];
  if (description === "Weight.Chart.Description.Progress") slots.push(weight(first), weight(last));
  return (
    <section className="card stack-sm" aria-labelledby={id}>
      <h2 className="item-title" id={id}>
        {texts("Weight.Chart.Title")}
      </h2>
      <WeightChart curve={curve} points={points} description={texts(description, ...slots)} />
      <p className="small muted">{note}</p>
    </section>
  );
}

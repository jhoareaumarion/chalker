import { timeZone, useToday } from "../../clock";
import { useData } from "../../data/useData";
import { readTrends } from "./readTrends";
import { TrendsView } from "./TrendsView";

export function Trends({ section }: { section?: string }) {
  const trends = useData(readTrends, useToday(), timeZone());
  return trends && <TrendsView trends={trends} section={section} />;
}

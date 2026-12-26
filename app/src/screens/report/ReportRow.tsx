import { Row } from "../../components/Row";
import { reports } from "../../reports/reports";
import { useStore } from "../../store";
import { texts } from "./words";

/** The row of Profil, between « Nouveautés » and « Confidentialité » as on the site. */
export function ReportRow() {
  const { length } = useStore(reports.waiting);
  const note = length === 0 ? undefined : length === 1 ? texts("Row.One") : texts("Row.Other", String(length));
  return <Row href="#/report" title={texts("Title")} note={note} />;
}

import { useRef } from "react";
import { Button } from "../../components/Button";
import { EmptyState } from "../../components/EmptyState";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { SearchField } from "../../components/SearchField";
import type { LiftList } from "../../rules/lift-list";
import { AddLift } from "./AddLift";
import { SectionTabs } from "./SectionTabs";
import { texts } from "./words";

// « Lifts » (Lifts/Index.cshtml): every lift of the catalogue, and the form that adds one.

function count({ total, filter, lifts }: LiftList) {
  if (filter === "") return total === 1 ? texts("Count.One") : texts("Count.Other", String(total));
  if (lifts.length === 0) return texts("Filtered.Zero", String(total));
  return lifts.length === 1
    ? texts("Filtered.One", String(total), filter)
    : texts("Filtered.Other", String(lifts.length), String(total), filter);
}

export interface LiftListViewProps {
  list: LiftList;
  /** As typed. */
  query: string;
  onQuery: (query: string) => void;
  showsProgress: boolean;
}

export function LiftListView({ list, query, onQuery, showsProgress }: LiftListViewProps) {
  const field = useRef<HTMLInputElement>(null);
  return (
    <div className="stack">
      <h1>{texts("Board.Title")}</h1>
      <SectionTabs current="/lifts" showsProgress={showsProgress} />
      <SearchField ref={field} label={texts("Filter.Label")} value={query} onChange={onQuery} />
      <p className="muted small num" role="status">
        {count(list)}
      </p>
      {list.filter !== "" && (
        <Button
          small
          look="ghost"
          onClick={() => {
            onQuery("");
            field.current?.focus();
          }}
        >
          {texts("Filter.Clear")}
        </Button>
      )}
      {list.lifts.length === 0 ? (
        <EmptyState picture="i-search" title={texts("NoMatch.Title")}>
          <p>{texts("NoMatch.Text", list.filter)}</p>
        </EmptyState>
      ) : (
        <List>
          {list.lifts.map(({ id, name }) => (
            <Row key={id} title={name} href={`#/lifts/${id}`} />
          ))}
        </List>
      )}
      <AddLift searched={list.lifts.length === 0 ? list.filter : ""} onAdded={() => onQuery("")} />
    </div>
  );
}

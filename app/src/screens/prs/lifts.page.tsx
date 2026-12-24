import { useState } from "react";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { liftListOf } from "../../rules/lift-list";
import { LiftListView } from "./LiftListView";
import { Loading } from "./Loading";
import { readLifts } from "./readers";

function Lifts() {
  const [query, setQuery] = useState("");
  const lifts = useData(readLifts);
  if (!lifts) return <Loading />;
  const { movements, showsProgress } = lifts;
  return (
    <LiftListView list={liftListOf(movements, query)} query={query} onQuery={setQuery} showsProgress={showsProgress} />
  );
}

export default page("/lifts", Lifts);

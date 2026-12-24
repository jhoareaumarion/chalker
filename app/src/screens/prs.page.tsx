import { useToday } from "../clock";
import { useData } from "../data/useData";
import { page } from "../page";
import { Loading } from "./prs/Loading";
import { PrBoardView } from "./prs/PrBoardView";
import { readBoard } from "./prs/readers";

function Prs() {
  const board = useData(readBoard, useToday());
  return board ? <PrBoardView {...board} /> : <Loading />;
}

export default page("/prs", Prs);

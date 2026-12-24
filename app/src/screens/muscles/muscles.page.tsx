import { useToday } from "../../clock";
import { readMuscleReview } from "../../data/muscles";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { MuscleReviewView } from "./MuscleReviewView";

function Muscles() {
  const review = useData(readMuscleReview, useToday());
  return review && <MuscleReviewView review={review} />;
}

export default page("/muscles", Muscles);

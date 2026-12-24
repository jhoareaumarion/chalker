import { useEffect } from "react";
import { useData } from "../../data/useData";
import { open } from "../../navigation";
import { page } from "../../page";
import { Loading } from "./Loading";
import { ProgressView } from "./ProgressView";
import { readProgress } from "./readers";

function Progress() {
  const progress = useData(readProgress);
  // The athlete hid their weight: there is no such page, as on the site.
  useEffect(() => {
    if (progress === null) open("/prs");
  }, [progress]);
  return progress ? <ProgressView {...progress} /> : <Loading />;
}

export default page("/prs/progress", Progress);

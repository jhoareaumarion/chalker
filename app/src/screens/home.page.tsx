import { catalogues } from "../catalogues";
import { useToday } from "../clock";
import { useData } from "../data/useData";
import { page } from "../page";
import type { Movement } from "../rules/movement";
import type { PartText } from "../rules/part-text";
import { save } from "../storage/database";
import { database } from "../storage/storage";
import { movements } from "../storage/tables";
import { partTexts, skillsetName } from "../texts/texts";
import { UpdateNotice } from "../update/UpdateNotice";
import { HomeForme } from "./home/HomeForme";
import { HomeCompleted, HomeHead } from "./home/HomeHead";
import { HomeProgression } from "./home/HomeProgression";
import { HomeToDo } from "./home/HomeToDo";
import { readHome } from "./home/readHome";

const words: PartText = {
  text: partTexts,
  skillsetName,
  warmupEnabled: true,
  skills: catalogues.skills,
  benchmarks: catalogues.benchmarks,
  movements: catalogues.movements,
};

/** « J'ai vu »: these movements are not announced again. */
async function seen(completed: readonly Movement[]) {
  const data = await database();
  const now = new Date().toISOString();
  await data.write(...completed.map((movement) => save(movements, { ...movement, completionSeenAt: now })));
}

function Home() {
  const today = useToday();
  const home = useData(readHome, today);
  return (
    <div className="stack-lg">
      <HomeHead today={today} />
      <UpdateNotice />
      {home && (
        <>
          <HomeCompleted names={home.completed.map((m) => m.name)} onSeen={() => void seen(home.completed)} />
          <HomeToDo toDo={home.toDo} offers={home.offers} today={today} words={words} movements={home.movements} />
          {home.forme && <HomeForme forme={home.forme} />}
          <HomeProgression force={home.force} skills={home.skills} muscles={home.muscles} />
        </>
      )}
    </div>
  );
}

export default page("/", Home);

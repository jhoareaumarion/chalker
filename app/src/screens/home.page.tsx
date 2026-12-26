import { useToday } from "../clock";
import { useData } from "../data/useData";
import { page } from "../page";
import type { Movement } from "../rules/movement";
import { save } from "../storage/database";
import { database } from "../storage/storage";
import { movements } from "../storage/tables";
import { UpdateNotice } from "../update/UpdateNotice";
import { AppsNotices } from "./apps/AppsNotices";
import { BackupNotice } from "./backup/BackupNotice";
import { CalendarLost } from "./bookings/CalendarLost";
import { NotGoingNotice } from "./bookings/NotGoing";
import { HomeForme } from "./home/HomeForme";
import { HomeCompleted, HomeHead } from "./home/HomeHead";
import { HomeProgression } from "./home/HomeProgression";
import { HomeToDo } from "./home/HomeToDo";
import { readHome } from "./home/readHome";
import { partWords } from "./sessions/words";
import { SwitchNotices } from "./switch/SwitchNotices";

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
      <BackupNotice />
      <SwitchNotices />
      <AppsNotices />
      <CalendarLost />
      <NotGoingNotice page="/" />
      {home && (
        <>
          <HomeCompleted names={home.completed.map((m) => m.name)} onSeen={() => void seen(home.completed)} />
          <HomeToDo
            toDo={home.toDo}
            shownClass={home.shownClass}
            next={home.next}
            offers={home.offers}
            today={today}
            words={partWords}
            movements={home.movements}
          />
          {home.forme && <HomeForme forme={home.forme} />}
          <HomeProgression force={home.force} skills={home.skills} muscles={home.muscles} />
        </>
      )}
    </div>
  );
}

export default page("/", Home);

import { localNow } from "../../clock";
import { Button } from "../../components/Button";
import type { BookedEvent } from "../../rules/bookings";
import { prepare } from "./preparing";
import { texts } from "./words";

/** « Préparer », or « Saisir » once the class has begun: the pages of « Nouvelle séance », with its day and its time. */
export function PrepareButton({ booking }: { booking: BookedEvent }) {
  const { day, time } = localNow();
  const begun = booking.day < day || (booking.day === day && booking.startsAt <= time);
  return (
    <Button small name={texts(begun ? "Log.Name" : "Prepare.Name", booking.name)} onClick={() => prepare(booking)}>
      {texts(begun ? "Log" : "Prepare")}
    </Button>
  );
}

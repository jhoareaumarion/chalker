import { type Booking, isOpenGym } from "../../rules/bookings";
import type { Day } from "../../rules/days";
import { NotGoingButton } from "./NotGoing";
import { PrepareButton } from "./PrepareButton";
import { texts, whenText } from "./words";

/** The next booked class, in « À faire » (2a to 2c of cours-peppy.html). It has no page: nothing to open. */
export function BookedToDo({ booking, today }: { booking: Booking; today: Day }) {
  return (
    <li>
      <article className="card todo-card">
        <h3 className="item-title item-title-split">{booking.name}</h3>
        <p className="muted small num">{whenText(booking, today)}</p>
        <p className="muted small">{texts("Booked")}</p>
        {isOpenGym(booking) && <p className="small todo-moves">{texts("Offer")}</p>}
        <p className="todo-action">
          <PrepareButton booking={booking} />
          <NotGoingButton booking={booking} />
        </p>
      </article>
    </li>
  );
}

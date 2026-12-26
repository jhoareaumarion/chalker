import { Tag } from "../../components/Tag";
import type { Booking } from "../../rules/bookings";
import { NotGoingButton } from "./NotGoing";
import { PrepareButton } from "./PrepareButton";
import { texts, timesText } from "./words";

/** A booked class among the sessions (2d of cours-peppy.html): « Réservé », never « Planifiée ». An item of a <ul>. */
export function BookedCard({ booking }: { booking: Booking }) {
  return (
    <li className="card session-fold planned">
      <div className="session-head">
        <h2 className="item-title">{booking.name}</h2>
        <Tag>{texts("Tag")}</Tag>
      </div>
      <p className="muted small num">{texts("Peppy", timesText(booking))}</p>
      <div className="title-row">
        <PrepareButton booking={booking} />
        <NotGoingButton booking={booking} />
      </div>
    </li>
  );
}

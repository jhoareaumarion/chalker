package eu.hoareaumarion.chalker;

import java.time.DateTimeException;
import java.time.Instant;
import java.time.LocalTime;
import java.time.ZoneId;
import java.time.ZonedDateTime;
import java.time.format.DateTimeFormatter;

/** The day and the times of a class where it takes place, whatever the time zone of the phone: a journey moves none. */
final class BookedTimes {

    private static final DateTimeFormatter TIME = DateTimeFormatter.ofPattern("HH:mm:ss");

    /** « 2026-12-31 », « 08:30:00 », « 10:00:00 ». */
    final String day;
    final String startsAt;
    final String endsAt;

    private BookedTimes(ZonedDateTime start, ZonedDateTime end) {
        day = start.toLocalDate().toString();
        startsAt = TIME.format(start);
        // A class is of one day, and never ends before its start.
        LocalTime last = end.toLocalDate().isAfter(start.toLocalDate()) ? LocalTime.of(23, 59, 59) : end.toLocalTime();
        endsAt = TIME.format(end.isBefore(start) || last.isBefore(start.toLocalTime()) ? start.toLocalTime() : last);
    }

    /** `zone` is that of the event; `here`, the one of the phone, when the event has none that is known. */
    static BookedTimes of(long start, long end, String zone, ZoneId here) {
        ZoneId there = here;
        try {
            if (zone != null) there = ZoneId.of(zone);
        } catch (DateTimeException unknown) {
            // The one of the phone.
        }
        return new BookedTimes(Instant.ofEpochMilli(start).atZone(there), Instant.ofEpochMilli(end).atZone(there));
    }
}

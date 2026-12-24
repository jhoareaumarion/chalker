package eu.hoareaumarion.chalker;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.time.ZoneId;
import java.util.ArrayList;
import java.util.List;
import java.util.Set;

/**
 * What the reminders of the list ask for at an instant. Nothing of Android here: tried by ReminderScheduleTest.
 *
 * A reminder keeps the day and the time on the clock of its plan: the instant is worked out in the zone of the phone as
 * it is, so it follows a journey and the change to summer time.
 */
final class ReminderSchedule {

    private ReminderSchedule() {}

    /** A reminder of a plan: due from `from` to `until`, in milliseconds after the start of the plan. */
    static final class Reminder {

        final String key;
        final String session;
        final String date;
        final String time;
        final long from;
        final long until;

        Reminder(String key, String session, String date, String time, long from, long until) {
            this.key = key;
            this.session = session;
            this.date = date;
            this.time = time;
            this.from = from;
            this.until = until;
        }
    }

    static final class Plan {

        /** To show now: not shown yet, and not held. */
        final List<Reminder> due = new ArrayList<>();
        /** The first instant from which another one is due; null when none is. */
        Long next;
    }

    /**
     * The start of a plan, as the site has it (SessionReminders.cs): a time that the clock skips in spring, or shows
     * twice in autumn, is taken at the standard offset.
     */
    static long start(String date, String time, ZoneId zone) {
        return LocalDateTime.of(LocalDate.parse(date), LocalTime.parse(time))
            .atZone(zone)
            .withLaterOffsetAtOverlap()
            .toInstant()
            .toEpochMilli();
    }

    /** @param held the session being done, which is not reminded of itself; null when none is. */
    static Plan plan(List<Reminder> reminders, Set<String> shown, String held, long now, ZoneId zone) {
        Plan plan = new Plan();
        for (Reminder reminder : reminders) {
            if (shown.contains(reminder.key) || reminder.session.equals(held)) continue;
            long start = start(reminder.date, reminder.time, zone);
            long from = start + reminder.from;
            if (now >= from) {
                if (now < start + reminder.until) plan.due.add(reminder);
            } else if (plan.next == null || from < plan.next) {
                plan.next = from;
            }
        }
        return plan;
    }
}

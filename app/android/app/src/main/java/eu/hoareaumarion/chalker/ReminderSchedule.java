package eu.hoareaumarion.chalker;

import java.time.DateTimeException;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.time.ZoneId;
import java.util.ArrayList;
import java.util.List;
import java.util.Set;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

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
        final String title;
        /** One of them is shown, drawn each time. */
        final List<String> bodies;
        /** What a tap opens. */
        final String address;
        /** Shown even when the reminders of the sessions are off. */
        final boolean always;

        Reminder(String key, String session, String date, String time, long from, long until, String title, List<String> bodies, String address, boolean always) {
            this.key = key;
            this.session = session;
            this.date = date;
            this.time = time;
            this.from = from;
            this.until = until;
            this.title = title;
            this.bodies = bodies;
            this.address = address;
            this.always = always;
        }
    }

    /** What the page gave (app/src/reminders/list.ts). */
    static final class Listed {

        final List<Reminder> reminders = new ArrayList<>();
        /** The name of the channel; null in the empty list of a phone that was given none. */
        String channel;
        /** The session being done; null when none is. */
        String held;
    }

    /**
     * Reads a list, all of it: a date or a time that cannot be read is found here, not at an alarm.
     *
     * @throws IllegalArgumentException when it cannot be read, as one written by another version of the app may be.
     */
    static Listed read(String text) {
        Listed listed = new Listed();
        try {
            JSONObject list = new JSONObject(text);
            JSONArray given = list.optJSONArray("reminders");
            if (given == null || given.length() == 0) return listed;
            listed.channel = list.getString("channel");
            listed.held = list.isNull("held") ? null : list.getString("held");
            JSONObject bodies = list.getJSONObject("bodies");
            for (int i = 0; i < given.length(); i++) {
                JSONObject one = given.getJSONObject(i);
                JSONArray lines = bodies.getJSONArray(one.getString("kind"));
                List<String> texts = new ArrayList<>();
                for (int line = 0; line < lines.length(); line++) texts.add(lines.getString(line));
                if (texts.isEmpty()) throw new IllegalArgumentException("A reminder without a text");
                LocalDate.parse(one.getString("date"));
                LocalTime.parse(one.getString("time"));
                listed.reminders.add(
                    new Reminder(
                        one.getString("key"),
                        one.getString("session"),
                        one.getString("date"),
                        one.getString("time"),
                        one.getLong("from"),
                        one.getLong("until"),
                        one.getString("title"),
                        texts,
                        one.getString("address"),
                        one.optBoolean("always")
                    )
                );
            }
        } catch (JSONException | DateTimeException error) {
            throw new IllegalArgumentException("A list of reminders that cannot be read", error);
        }
        return listed;
    }

    /** Those to show when the reminders of the sessions are on, or off. */
    static List<Reminder> wanted(List<Reminder> reminders, boolean enabled) {
        List<Reminder> wanted = new ArrayList<>();
        for (Reminder reminder : reminders) if (enabled || reminder.always) wanted.add(reminder);
        return wanted;
    }

    static final class Plan {

        /** To show now: not shown yet, and not held. */
        final List<Reminder> due = new ArrayList<>();
        /** The first instant from which another one is due, held or not: its session may be over by then; null when none is. */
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
            if (shown.contains(reminder.key)) continue;
            long start = start(reminder.date, reminder.time, zone);
            long from = start + reminder.from;
            if (now >= from) {
                if (now < start + reminder.until && !reminder.session.equals(held)) plan.due.add(reminder);
            } else if (plan.next == null || from < plan.next) {
                plan.next = from;
            }
        }
        return plan;
    }
}

package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNull;

import java.time.Instant;
import java.time.ZoneId;
import java.util.List;
import java.util.Set;
import java.util.stream.Collectors;
import org.junit.Test;

public class ReminderScheduleTest {

    private static final ZoneId PARIS = ZoneId.of("Europe/Paris");
    private static final long HOUR = 3_600_000;

    /** Those of a plan of 24 December at noon, as the page lists them. */
    private static final ReminderSchedule.Reminder BEFORE =
        new ReminderSchedule.Reminder("a|before", "a", "2026-12-24", "12:00:00", -HOUR, 0);
    private static final ReminderSchedule.Reminder AFTER =
        new ReminderSchedule.Reminder("a|after", "a", "2026-12-24", "12:00:00", HOUR, 13 * HOUR);

    private static long at(String instant) {
        return Instant.parse(instant).toEpochMilli();
    }

    private static List<String> due(String now, Set<String> shown, String held) {
        return ReminderSchedule.plan(List.of(BEFORE, AFTER), shown, held, at(now), PARIS).due.stream()
            .map(reminder -> reminder.key)
            .collect(Collectors.toList());
    }

    private static Long next(String now, Set<String> shown, String held) {
        return ReminderSchedule.plan(List.of(BEFORE, AFTER), shown, held, at(now), PARIS).next;
    }

    @Test
    public void anHourBeforeUntilTheStartThenAnHourAfterForTwelveHours() {
        assertEquals(List.of(), due("2026-12-24T09:59:59Z", Set.of(), null));
        assertEquals(Long.valueOf(at("2026-12-24T10:00:00Z")), next("2026-12-24T09:59:59Z", Set.of(), null));
        assertEquals(List.of("a|before"), due("2026-12-24T10:00:00Z", Set.of(), null));
        assertEquals(List.of("a|before"), due("2026-12-24T10:59:59Z", Set.of(), null));
        assertEquals(List.of(), due("2026-12-24T11:00:00Z", Set.of(), null));
        assertEquals(List.of("a|after"), due("2026-12-24T12:00:00Z", Set.of(), null));
        assertEquals(List.of("a|after"), due("2026-12-24T23:59:59Z", Set.of(), null));
        assertEquals(List.of(), due("2026-12-25T00:00:00Z", Set.of(), null));
        assertNull(next("2026-12-25T00:00:00Z", Set.of(), null));
    }

    @Test
    public void shownOnceAndTheNextOneIsTheLaterOne() {
        assertEquals(List.of(), due("2026-12-24T10:00:00Z", Set.of("a|before"), null));
        assertEquals(Long.valueOf(at("2026-12-24T12:00:00Z")), next("2026-12-24T10:00:00Z", Set.of("a|before"), null));
    }

    @Test
    public void theSessionBeingDoneIsNotReminded() {
        assertEquals(List.of(), due("2026-12-24T10:00:00Z", Set.of(), "a"));
        assertNull(next("2026-12-24T09:00:00Z", Set.of(), "a"));
        assertEquals(List.of("a|before"), due("2026-12-24T10:00:00Z", Set.of(), "b"));
    }

    @Test
    public void theTimeOfAPlanIsThatOfTheClockWhereThePhoneIs() {
        assertEquals(at("2026-12-24T17:00:00Z"), ReminderSchedule.start("2026-12-24", "12:00", ZoneId.of("America/New_York")));
        assertEquals(at("2027-07-24T10:00:00Z"), ReminderSchedule.start("2027-07-24", "12:00", PARIS));
    }

    /** As the site (GetUtcOffset of .NET): the standard offset for a time the clock skips or shows twice. */
    @Test
    public void theChangesToAndFromSummerTime() {
        assertEquals(at("2027-03-28T01:30:00Z"), ReminderSchedule.start("2027-03-28", "02:30", PARIS));
        assertEquals(at("2027-10-31T01:30:00Z"), ReminderSchedule.start("2027-10-31", "02:30", PARIS));
    }
}

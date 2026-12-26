package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertThrows;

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
        reminder("a|before", -HOUR, 0);
    private static final ReminderSchedule.Reminder AFTER =
        reminder("a|after", HOUR, 13 * HOUR);

    private static ReminderSchedule.Reminder reminder(String key, long from, long until) {
        return new ReminderSchedule.Reminder(key, "a", "2026-12-24", "12:00:00", from, until, "Titre", List.of("Texte"), "/sessions/a", false);
    }

    private static final String LIST =
        "{\"channel\":\"Rappels\",\"held\":null,\"bodies\":{\"before\":[\"Un\",\"Deux\"]},\"reminders\":[{\"key\":\"a|before\","
        + "\"session\":\"a\",\"kind\":\"before\",\"date\":\"2026-12-24\",\"time\":\"12:00:00\",\"from\":-3600000,\"until\":0,"
        + "\"title\":\"Titre\",\"address\":\"/sessions/a\"}]}";

    @Test
    public void theListOfThePageIsRead() {
        ReminderSchedule.Listed listed = ReminderSchedule.read(LIST);

        assertEquals("Rappels", listed.channel);
        assertNull(listed.held);
        assertEquals(List.of("Un", "Deux"), listed.reminders.get(0).bodies);
        assertEquals(-HOUR, listed.reminders.get(0).from);
        assertEquals(List.of(), ReminderSchedule.read("{}").reminders);
    }

    /** The warning of a brand has nothing to do with the sessions; Android alone keeps it back (ReminderCenter.allowed). */
    @Test
    public void withTheRemindersOffOnlyWhatIsAlwaysSaidIsLeft() {
        String always = LIST.replace("\"title\"", "\"always\":true,\"title\"");

        assertEquals(List.of(), ReminderSchedule.wanted(ReminderSchedule.read(LIST).reminders, false));
        assertEquals(1, ReminderSchedule.wanted(ReminderSchedule.read(LIST).reminders, true).size());
        assertEquals(1, ReminderSchedule.wanted(ReminderSchedule.read(always).reminders, false).size());
    }

    /** As one written by another version may be: the phone then drops it (ReminderCenter.refresh). */
    @Test
    public void aListThatCannotBeReadIsRefusedWhole() {
        for (String broken : new String[] {
            "",
            "[1]",
            LIST.substring(0, 40),
            LIST.replace("2026-12-24", "24/12/2026"),
            LIST.replace("12:00:00", "midi"),
            LIST.replace("\"from\":-3600000,", ""),
            LIST.replace("\"kind\":\"before\"", "\"kind\":\"later\""),
            LIST.replace("[\"Un\",\"Deux\"]", "[]"),
        }) {
            assertThrows(broken, IllegalArgumentException.class, () -> ReminderSchedule.read(broken));
        }
    }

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
        // Android may have stopped the app by then, and the run with it.
        assertEquals(Long.valueOf(at("2026-12-24T10:00:00Z")), next("2026-12-24T09:00:00Z", Set.of(), "a"));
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

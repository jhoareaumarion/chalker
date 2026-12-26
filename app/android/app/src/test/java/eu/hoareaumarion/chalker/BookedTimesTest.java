package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertEquals;

import java.time.Instant;
import java.time.ZoneId;
import org.junit.Test;

public class BookedTimesTest {

    private static final ZoneId PARIS = ZoneId.of("Europe/Paris");

    private static String times(String start, String end, String zone, ZoneId here) {
        BookedTimes times = BookedTimes.of(Instant.parse(start).toEpochMilli(), Instant.parse(end).toEpochMilli(), zone, here);
        return times.day + " " + times.startsAt + " " + times.endsAt;
    }

    @Test
    public void aClassKeepsTheTimeOfItsBoxDuringAJourney() {
        String expected = "2026-12-31 08:30:00 10:00:00";

        assertEquals(expected, times("2026-12-31T07:30:00Z", "2026-12-31T09:00:00Z", "Europe/Paris", PARIS));
        assertEquals(expected, times("2026-12-31T07:30:00Z", "2026-12-31T09:00:00Z", "Europe/Paris", ZoneId.of("Asia/Tokyo")));
    }

    @Test
    public void withoutAKnownTimeZoneItIsThatOfThePhone() {
        assertEquals("2026-07-01 18:30:00 19:30:00", times("2026-07-01T16:30:00Z", "2026-07-01T17:30:00Z", null, PARIS));
        assertEquals("2026-07-01 18:30:00 19:30:00", times("2026-07-01T16:30:00Z", "2026-07-01T17:30:00Z", "Nowhere/Here", PARIS));
    }

    @Test
    public void itStaysWithinItsDay() {
        assertEquals("2026-12-31 23:00:00 23:59:59", times("2026-12-31T22:00:00Z", "2026-12-31T23:30:00Z", "Europe/Paris", PARIS));
        assertEquals("2026-12-31 08:30:00 08:30:00", times("2026-12-31T07:30:00Z", "2026-12-31T07:00:00Z", "Europe/Paris", PARIS));
    }
}

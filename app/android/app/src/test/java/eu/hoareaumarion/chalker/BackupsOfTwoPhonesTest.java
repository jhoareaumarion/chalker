package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

import eu.hoareaumarion.chalker.Backups.Answer;
import eu.hoareaumarion.chalker.Backups.Problem;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.MessageDigest;
import java.time.DayOfWeek;
import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.time.temporal.TemporalAdjusters;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.TimeUnit;
import org.json.JSONArray;
import org.json.JSONObject;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

/** Two phones of one athlete and the homelab, which keeps what BackupRotation.cs keeps. */
public class BackupsOfTwoPhonesTest {

    private static final String KEY = "7Q4MX2KD9TRP0AHW6BVN3CE2";
    private static final long DAY = TimeUnit.DAYS.toMillis(1);

    @Rule
    public final TemporaryFolder folder = new TemporaryFolder();

    private long now = Instant.parse("2026-12-01T02:12:00Z").toEpochMilli();
    private final List<JSONObject> stored = new ArrayList<>();
    /** What the logbook held, by backup. */
    private final List<String> sent = new ArrayList<>();

    private final APhone former = new APhone("former");
    private final APhone next = new APhone("next");

    @Test
    public void aPhoneLeftInADrawerSendsNothingMore() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        restore(next, former, 0);
        for (int day = 1; day <= 40; day++) {
            now += DAY;
            // Each one first, some nights: Android decides of the moment.
            if (day % 2 == 0) former.night("old 1");
            next.night("new " + day);
            if (day % 2 == 1) former.night("old 1");
            assertEquals("new " + day, sent.get(sent.size() - 1));
        }
        assertEquals(41, sent.size());
        assertEquals(10, stored.size());
        assertEquals(Problem.OTHER_PHONE, former.backups.view().failed());
        assertNull(next.backups.view().failed());
    }

    @Test
    public void onlyTheButtonTakesOverAndTheOtherOnePauses() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        restore(next, former, 0);
        now += DAY;
        next.night("new 1");

        former.mark = "old 2";
        assertFalse(former.asked());
        assertEquals(Problem.OTHER_PHONE, former.backups.view().failed());
        assertEquals(2, sent.size());

        former.backups.takeOver();
        former.asked();
        assertNull(former.backups.view().failed());
        assertEquals("old 2", sent.get(2));
        now += DAY;
        next.night("new 2");
        assertEquals(Problem.OTHER_PHONE, next.backups.view().failed());
        former.night("old 3");
        assertEquals("old 3", sent.get(3));

        next.backups.takeOver();
        next.asked();
        assertEquals("new 2", sent.get(4));
        now += DAY;
        former.night("old 4");
        assertEquals(Problem.OTHER_PHONE, former.backups.view().failed());
        assertEquals(5, sent.size());
    }

    @Test
    public void takingOverWithoutANetworkIsKeptForTheNight() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        restore(next, former, 0);
        now += DAY;
        next.night("new 1");
        former.backups.takeOver();
        former.offline = true;
        assertTrue(former.asked());
        former.offline = false;
        former.restart();
        former.night("old 1"); // nothing changed, and it is the one to keep all the same
        assertEquals("old 1", sent.get(2));
    }

    @Test
    public void anAnswerThatNeverCameIsNotAnotherPhone() {
        former.backups.turnOn(false);
        former.night("old 1");
        now += DAY;
        former.losesTheAnswer = true;
        former.night("old 2");
        assertEquals(Problem.CUT, former.backups.view().failed());
        assertEquals(2, sent.size());
        former.losesTheAnswer = false;
        former.restart();
        former.night("old 2");
        assertNull(former.backups.view().failed());
        assertEquals(2, sent.size()); // the homelab has it: not sent again
        assertEquals(stored.get(1).optString("id"), former.backups.view().last().id());
        now += DAY;
        former.night("old 3");
        assertEquals("old 3", sent.get(2));
    }

    @Test
    public void anOldDateRestoredByMistakeTakesNoPlace() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        now += DAY;
        former.night("old 2");
        restore(next, former, 0);
        assertTrue(next.backups.view().on());
        next.night("old 1"); // the same day, unchanged
        assertEquals(2, sent.size());
        // The right one, then.
        restore(next, former, 1);
        now += DAY;
        next.night("new 1");
        assertEquals(List.of("old 1", "old 2", "new 1"), sent);
        assertEquals(3, stored.size());
    }

    @Test
    public void noneAtAllIsNotAnotherPhone() {
        former.backups.turnOn(false);
        former.night("old 1");
        stored.clear();
        former.night("old 1");
        assertNull(former.backups.view().failed());
        assertEquals(2, sent.size());
    }

    @Test
    public void whatAFormerVersionOfTheAppKeptIsNotAnotherPhone() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        now += DAY;
        former.losesTheAnswer = true;
        former.night("old 2");
        former.losesTheAnswer = false;
        JSONObject kept = new JSONObject(former.kept);
        for (String unknown : new String[] { "seen", "takesOver", "sending", "sendingMark" }) kept.remove(unknown);
        former.kept = kept.toString();
        former.restart();
        former.night("old 2");
        assertNull(former.backups.view().failed());
        assertEquals("old 2", sent.get(sent.size() - 1));
    }

    @Test
    public void aBackupMadeDuringTheRestoreIsOurs() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        Backups.Stored listed = former.backups.restorable().get(0);
        now += 1000;
        former.night("old 2");
        former.mark = "old 1";
        former.backups.restored(former.account(), listed);
        now += DAY;
        former.night("old 3");
        assertNull(former.backups.view().failed());
        assertEquals(List.of("old 1", "old 2", "old 3"), sent);
    }

    @Test
    public void thePageOfAPausedPhoneShowsNoBackupOfTheOther() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        restore(next, former, 0);
        now += 3_600_000;
        next.night("new 1"); // the same day: that of the former phone goes
        assertEquals(1, former.backups.list().size());
        assertEquals(Problem.OTHER_PHONE, former.backups.view().failed());
        assertNull(former.backups.view().last());
        former.restart();
        assertNull(former.backups.view().last());
        now += 8 * DAY;
        former.mark = "old 2";
        former.backups.view();
        now += 2 * DAY;
        former.backups.list(); // looking at the page does not put the warning off
        assertTrue(former.backups.view().late());
    }

    @Test
    public void theAppStoppedJustAfterTheReplacementSendsNothing() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        now += DAY;
        former.night("old 2");
        Backups.Stored newest = former.backups.restorable().get(0);
        former.backups.restoring(former.account(), newest);
        former.mark = "old 1";
        former.restart();
        former.night("old 1");
        assertNull(former.backups.view().failed());
        assertEquals(2, sent.size());
        now += DAY;
        former.night("new 1");
        assertEquals(List.of("old 1", "old 2", "new 1"), sent);
    }

    @Test
    public void theAppStoppedJustBeforeTheReplacementGoesOnAsBefore() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        former.mark = "old 2";
        former.backups.restoring(former.account(), former.backups.restorable().get(0));
        former.restart();
        former.night("old 2");
        assertEquals(List.of("old 1", "old 2"), sent);
    }

    @Test
    public void noBackupIsMadeWhileTheLogbookIsReplaced() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        former.backups.restoring(former.account(), former.backups.restorable().get(0));
        assertFalse(former.night("old 2"));
        assertEquals(1, sent.size());
        former.backups.notRestored();
        former.night("old 2");
        assertEquals(2, sent.size());
    }

    @Test
    public void oneThatArrivedThoughItWasStoppedIsNotAnotherPhone() throws Exception {
        former.backups.turnOn(false);
        former.night("old 1");
        Backups.Stored listed = former.backups.restorable().get(0);
        now += DAY;
        former.losesTheAnswer = true;
        former.night("old 2");
        former.losesTheAnswer = false;
        former.mark = "old 1";
        former.backups.restored(former.account(), listed);
        now += DAY;
        former.night("old 1");
        assertNull(former.backups.view().failed());
        assertEquals(2, sent.size());
        former.night("new 1");
        assertEquals("new 1", sent.get(2));
    }

    private void restore(APhone on, APhone from, int which) throws Exception {
        on.mark = sent.get(which);
        on.backups.restored(from.account(), on.backups.restorable().get(0));
    }

    private void rotate() {
        Set<LocalDate> days = new HashSet<>();
        Set<LocalDate> weeks = new HashSet<>();
        List<JSONObject> kept = new ArrayList<>();
        for (int at = stored.size() - 1; at >= 0; at--) {
            LocalDate day = Instant.parse(stored.get(at).optString("receivedAt")).atZone(ZoneOffset.UTC).toLocalDate();
            if (!days.add(day)) continue;
            boolean weekly = weeks.add(day.with(TemporalAdjusters.previousOrSame(DayOfWeek.MONDAY)));
            if (days.size() <= 7 || (weekly && weeks.size() <= 4)) kept.add(0, stored.get(at));
        }
        stored.clear();
        stored.addAll(kept);
    }

    private final class APhone implements Backups.Phone {

        final String name;
        String kept;
        String mark;
        boolean offline;
        boolean losesTheAnswer;
        Backups backups;

        APhone(String name) {
            this.name = name;
            restart();
        }

        void restart() {
            backups = new Backups(this);
            backups.follow("the question");
        }

        boolean night(String holds) {
            mark = holds;
            now += 60_000;
            return backups.run(0, () -> false);
        }

        boolean asked() {
            now += 60_000;
            return backups.run(now, () -> false);
        }

        @Override
        public long now() {
            return now;
        }

        @Override
        public String account() {
            return "athlete@exemple.fr";
        }

        @Override
        public String key() {
            return KEY;
        }

        @Override
        public String mark(String sql) {
            return mark;
        }

        @Override
        public Backups.Copy copy(String sql) throws Exception {
            File copy = new File(folder.getRoot(), name + "-copy");
            Files.write(copy.toPath(), ByteBuffer.allocate(100).put(mark.getBytes(StandardCharsets.UTF_8)).array());
            return new Backups.Copy(copy, mark);
        }

        @Override
        public void discard() {}

        @Override
        public File sealed() {
            return new File(folder.getRoot(), name + "-sealed");
        }

        @Override
        public Answer send(String method, String path, Map<String, String> headers, Homelab.Body body)
            throws Backups.Refused, IOException {
            if (offline) throw new Backups.Refused(Problem.OFFLINE);
            try {
                if (method.equals("GET")) {
                    JSONArray all = new JSONArray();
                    for (int at = stored.size() - 1; at >= 0; at--) all.put(stored.get(at));
                    return new Answer(200, new JSONObject().put("backups", all).toString());
                }
                ByteArrayOutputStream received = new ByteArrayOutputStream();
                body.writeTo(received);
                JSONObject one = new JSONObject()
                    .put("id", "backup-" + sent.size())
                    .put("receivedAt", Instant.ofEpochMilli(now).toString())
                    .put("size", received.size())
                    .put("sha256", Backups.hexadecimal(MessageDigest.getInstance("SHA-256").digest(received.toByteArray())));
                stored.add(one);
                sent.add(mark);
                rotate();
                if (losesTheAnswer) throw new Backups.Refused(Problem.CUT);
                return new Answer(201, one.toString());
            } catch (Backups.Refused | IOException given) {
                throw given;
            } catch (Exception impossible) {
                throw new AssertionError(impossible);
            }
        }

        @Override
        public String read() {
            return kept;
        }

        @Override
        public void write(String text) {
            kept = text;
        }

        @Override
        public void changed() {}

        @Override
        public void progress(long done, long total) {}
    }
}

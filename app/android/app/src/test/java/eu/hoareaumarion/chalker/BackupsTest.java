package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

import eu.hoareaumarion.chalker.Backups.Answer;
import eu.hoareaumarion.chalker.Backups.Problem;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.MessageDigest;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import org.json.JSONArray;
import org.json.JSONObject;
import org.junit.Before;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

public class BackupsTest {

    private static final long DAY = TimeUnit.DAYS.toMillis(1);
    private static final long NIGHT = Instant.parse("2026-12-23T02:12:00Z").toEpochMilli();

    @Rule
    public final TemporaryFolder folder = new TemporaryFolder();

    private Made phone;
    private Backups backups;

    @Before
    public void prepare() {
        phone = new Made();
        backups = new Backups(phone);
        backups.follow("the question");
    }

    @Test
    public void nothingLeavesBeforeTheyAreOn() {
        assertFalse(backups.run(0, () -> false));
        assertEquals(List.of(), phone.calls);
        assertFalse(backups.view().on());
    }

    @Test
    public void oneIsMadeWhenSomethingChangedAndNotOtherwise() {
        backups.turnOn(false);
        assertFalse(night());
        assertEquals(1, phone.stored.size());
        assertEquals("the logbook 1", phone.sent());

        assertFalse(night());
        assertEquals(1, phone.stored.size());

        phone.mark = "2";
        night();
        assertEquals("the logbook 2", phone.sent());
        assertEquals(2, phone.stored.size());
        assertEquals(phone.stored.get(1), backups.view().last().id());
        assertNothingLeft();
    }

    /** The switch names a backup only when it holds the logbook as it is. */
    @Test
    public void itSaysWhatTheLogbookHeldInTheLastOneThatThisPhoneMade() throws Exception {
        assertNull(backups.view().mark());
        backups.turnOn(false);
        night();
        assertEquals(phone.mark, backups.view().mark());
        assertEquals(phone.mark, new Backups(phone).view().mark());
        phone.mark = "2";
        assertEquals("1", backups.view().mark());

        // An older one is restored: the newest of the homelab does not hold this logbook.
        Backups.Stored newest = backups.view().last();
        backups.restoring(phone.account(), newest);
        phone.mark = "3";
        backups.restored(phone.account(), newest);
        assertEquals(newest.id(), backups.view().last().id());
        assertNull(backups.view().mark());
        phone.mark = "4";
        night();
        assertEquals("4", backups.view().mark());
    }

    @Test
    public void theAthleteGetsOneEvenWithoutAChange() {
        backups.turnOn(false);
        night();
        backups.run(phone.now + 1, () -> false);
        assertEquals(2, phone.stored.size());
        // Pressed while the one before was being made: that one has everything.
        backups.run(phone.now, () -> false);
        assertEquals(2, phone.stored.size());
    }

    @Test
    public void whatWasConfirmedIsStillThereAfterARestartOfThePhone() {
        backups.turnOn(false);
        night();
        Backups again = new Backups(phone);
        assertTrue(again.isOn());
        assertTrue(again.keyUsed());
        assertEquals(phone.stored.get(0), again.view().last().id());
        again.run(0, () -> false);
        assertEquals(1, phone.stored.size());
    }

    @Test
    public void aBackupIsNeverSaidToBeThereWhenItIsNot() {
        backups.turnOn(false);
        night();
        String first = backups.view().last().id();
        phone.mark = "2";
        for (Object[] one : new Object[][] {
            { 408, Problem.CUT },
            { 422, Problem.CUT },
            { 409, Problem.FULL },
            { 413, Problem.TOO_LARGE },
            { 429, Problem.UNAVAILABLE },
            { 500, Problem.UNAVAILABLE },
            { 200, Problem.UNAVAILABLE },
        }) {
            phone.status = (int) one[0];
            assertEquals(((Problem) one[1]).passing, night());
            assertEquals(one[1], backups.view().failed());
            assertEquals(first, backups.view().last().id());
        }
        phone.status = 201;
        phone.damages = true;
        night();
        assertEquals(Problem.CUT, backups.view().failed());
        assertEquals(first, backups.view().last().id());

        phone.damages = false;
        for (Problem refused : new Problem[] { Problem.OFFLINE, Problem.SIGNED_OUT, Problem.REFUSED, Problem.UNAVAILABLE }) {
            phone.refuses = refused;
            assertEquals(refused.passing, night());
            assertEquals(refused, backups.view().failed());
            assertEquals(first, backups.view().last().id());
        }
        assertNothingLeft();

        phone.refuses = null;
        assertFalse(night());
        assertNull(backups.view().failed());
        assertEquals("the logbook 2", phone.sent());
    }

    @Test
    public void aFullPhoneAndACopyThatFails() {
        backups.turnOn(false);
        phone.breaks = new IOException("write failed: ENOSPC (No space left on device)");
        night();
        assertEquals(Problem.NO_ROOM, backups.view().failed());
        phone.breaks = new IllegalStateException("something else");
        night();
        assertEquals(Problem.FAILED, backups.view().failed());
        assertEquals(0, phone.stored.size());
        assertNothingLeft();
    }

    @Test
    public void anEmptyLogbookIsNotSent() {
        backups.turnOn(false);
        phone.mark = null;
        assertFalse(night());
        assertEquals(List.of(), phone.calls);
        assertNull(backups.view().last());
    }

    @Test
    public void withoutItsKeyThePhoneSendsNothing() {
        backups.turnOn(false);
        phone.key = null;
        assertFalse(night());
        assertEquals(0, phone.stored.size());
        assertEquals(Problem.NO_KEY, backups.view().failed());
        phone.key = KEY;
        backups.keyIsNew(true);
        assertNull(backups.view().failed());
    }

    @Test
    public void sevenDaysCountOnlyWhenSomethingChanged() {
        backups.turnOn(false);
        night();
        phone.now += 30 * DAY;
        assertFalse(backups.view().late());
        // The first entry after a break: the night has not come yet.
        phone.mark = "2";
        assertFalse(backups.view().late());
        phone.now += DAY / 2;
        assertFalse(backups.view().late());
        phone.now += DAY;
        assertTrue(backups.view().late());
        night();
        assertFalse(backups.view().late());
    }

    @Test
    public void theFirstOneIsLateToo() {
        backups.turnOn(false);
        phone.refuses = Problem.OFFLINE;
        night();
        phone.now += 6 * DAY + DAY / 2;
        assertFalse(backups.view().late());
        phone.now += DAY;
        assertTrue(backups.view().late());
        assertNull(backups.view().last());
    }

    @Test
    public void aClockThatMovesNeitherHidesAChangeNorStopsTheBackups() {
        backups.turnOn(false);
        night();
        phone.now -= 400 * DAY;
        assertTrue(backups.isOverdue());
        phone.mark = "2";
        night();
        assertEquals(2, phone.stored.size());
        assertFalse(backups.isOverdue());
        phone.now += 800 * DAY;
        assertTrue(backups.isOverdue());
        assertFalse(backups.view().late());
    }

    @Test
    public void oneThatWentFromTheHomelabIsMadeAgain() throws Exception {
        backups.turnOn(false);
        night();
        phone.stored.clear();
        backups.list();
        assertNull(backups.view().last());
        night();
        assertEquals(1, phone.stored.size());

        phone.stored.clear();
        night(); // it asks by itself
        assertEquals(1, phone.stored.size());
    }

    @Test
    public void theyGoToNoOtherAccount() throws Exception {
        backups.turnOn(false);
        night();
        phone.account = "other@exemple.fr";
        phone.mark = "2";
        phone.calls.clear();
        assertFalse(night());
        assertFalse(backups.run(phone.now, () -> false)); // asked, or right after the sign-in
        assertEquals(Problem.OTHER_ACCOUNT, backups.view().failed());
        assertNotNull(backups.view().last()); // that of the first account is still there
        assertThrows(Backups.Refused.class, () -> backups.turnOff(true));
        assertThrows(Backups.Refused.class, () -> backups.list());
        assertEquals(List.of(), phone.calls);
        assertTrue(backups.isOn());

        phone.account = "athlete@exemple.fr";
        assertNull(backups.view().failed());
        night();
        assertNull(backups.view().failed());

        phone.account = null; // the sign-in has ended: it is still there
        assertNotNull(backups.view().last());
        assertEquals(Problem.SIGNED_OUT, backups.view().failed());

        // Off, then on: the choice of another account, unless it is only to undo.
        phone.account = "other@exemple.fr";
        backups.turnOff(false);
        assertThrows(Backups.Refused.class, () -> backups.turnOff(true));
        backups.turnOn(true);
        assertEquals("athlete@exemple.fr", backups.view().owner());
        backups.turnOff(false);
        backups.turnOn(false);
        assertEquals("other@exemple.fr", new Backups(phone).view().owner());
        assertNull(backups.view().last());
        night();
        assertNotNull(backups.view().last());
        assertNull(backups.view().failed());

        backups.turnOff(true);
        assertNull(backups.view().owner()); // nothing is left there
    }

    @Test
    public void anAccountThatChangesMeanwhileGetsNothing() {
        backups.turnOn(false);
        phone.whileCopying = () -> phone.account = "other@exemple.fr";
        night();
        assertEquals(0, phone.stored.size());
        assertEquals(Problem.OTHER_ACCOUNT, backups.view().failed());
        assertNothingLeft();
    }

    @Test
    public void turningOffLeavesThemOrErasesAll() throws Exception {
        backups.turnOn(false);
        night();
        backups.turnOff(false);
        assertFalse(backups.view().on());
        assertEquals(1, phone.stored.size());
        assertFalse(night());

        backups.turnOn(false);
        phone.refuses = Problem.OFFLINE;
        assertThrows(Backups.Refused.class, () -> backups.turnOff(true));
        assertTrue(backups.view().on());
        assertNotNull(backups.view().last());

        phone.refuses = null;
        backups.turnOff(true);
        assertFalse(backups.view().on());
        assertNull(backups.view().last());
        assertEquals(0, phone.stored.size());
    }

    @Test
    public void nothingIsLeftOnceForgotten() throws Exception {
        backups.turnOn(false);
        night();
        Files.write(phone.sealed().toPath(), new byte[1]);
        Files.write(new File(phone.sealed().getPath() + ".partial").toPath(), new byte[1]);
        backups.turnOff(false);
        backups.forget();
        assertFalse(new Backups(phone).keyUsed());
        assertNull(new Backups(phone).view().last());
        assertFalse(phone.kept.contains(phone.stored.get(0)));
        assertFalse(phone.kept.contains("athlete@exemple.fr"));
        assertFalse(new File(phone.sealed().getPath() + ".partial").exists());
        assertNothingLeft();
    }

    @Test
    public void erasingStopsTheOneThatIsBeingMade() throws Exception {
        backups.turnOn(false);
        CountDownLatch copying = new CountDownLatch(1);
        phone.whileCopying = () -> {
            copying.countDown();
            while (!phone.erasingWaits()) Thread.onSpinWait();
        };
        Thread worker = new Thread(this::night);
        worker.start();
        assertTrue(copying.await(5, TimeUnit.SECONDS));
        phone.eraser = Thread.currentThread();
        backups.turnOff(true);
        worker.join(5000);
        assertFalse(worker.isAlive());
        assertEquals(0, phone.stored.size());
        assertFalse(backups.view().running());
        assertNothingLeft();
    }

    @Test
    public void twoAtTheSameTimeMakeOne() throws Exception {
        backups.turnOn(false);
        List<Integer> together = new ArrayList<>();
        int[] making = { 0 };
        phone.whileCopying = () -> {
            synchronized (making) {
                together.add(++making[0]);
            }
            Thread.sleep(50);
            synchronized (making) {
                making[0]--;
            }
        };
        Thread night = new Thread(this::night);
        Thread asked = new Thread(() -> backups.run(phone.now, () -> false));
        night.start();
        asked.start();
        night.join(5000);
        asked.join(5000);
        assertEquals(List.of(1), together);
        assertEquals(1, phone.stored.size());
    }

    @Test
    public void whatAndroidStopsIsNotSent() {
        backups.turnOn(false);
        boolean[] stopped = { false };
        phone.whileCopying = () -> stopped[0] = true;
        backups.run(0, () -> stopped[0]);
        assertEquals(0, phone.stored.size());
        assertNull(backups.view().last());
        assertNothingLeft();
    }

    @Test
    public void aStrangeAnswerNamesNoOtherAddress() {
        backups.turnOn(false);
        phone.list = "{\"backups\":[{\"id\":\"../account\",\"receivedAt\":\"2026-12-23T02:12:00Z\",\"size\":1}]}";
        assertThrows(Backups.Refused.class, () -> backups.turnOff(true));
        assertEquals(List.of("GET /api/v1/backups"), phone.calls);
    }

    private boolean night() {
        return backups.run(0, () -> false);
    }

    private void assertNothingLeft() {
        assertFalse(phone.sealed().exists());
        assertFalse(phone.copy.exists());
    }

    private static final String KEY = "K7QM4TRP9XWDH2VN6BFJ8CYV";

    /** Where SQLite writes the version of the schema, and enough for its header. */
    private static final int VERSION = 60;
    private static final int HEAD = 100;

    private static byte[] database(String text) {
        byte[] content = text.getBytes(StandardCharsets.US_ASCII);
        byte[] all = new byte[HEAD + content.length];
        ByteBuffer.wrap(all).putInt(VERSION, 1);
        System.arraycopy(content, 0, all, HEAD, content.length);
        return all;
    }

    private interface Step {
        void run() throws Exception;
    }

    /** A phone and a homelab in memory. */
    private final class Made implements Backups.Phone {

        long now = NIGHT;
        String account = "athlete@exemple.fr";
        String key = KEY;
        String mark = "1";
        String kept;
        final File copy = new File(folder.getRoot(), "copy");
        final List<String> calls = new ArrayList<>();
        final List<String> stored = new ArrayList<>();
        byte[] body;
        int status = 201;
        boolean damages;
        Problem refuses;
        Exception breaks;
        Step whileCopying = () -> {};
        String list;
        volatile Thread eraser;

        boolean erasingWaits() {
            return eraser != null && eraser.getState() == Thread.State.WAITING;
        }

        /** What the last backup holds. */
        String sent() {
            try {
                File into = folder.newFile();
                BackupFile.open(new ByteArrayInputStream(body), KEY, 1, into);
                byte[] all = Files.readAllBytes(into.toPath());
                return new String(all, HEAD, all.length - HEAD, StandardCharsets.US_ASCII);
            } catch (Exception failure) {
                throw new AssertionError(failure);
            }
        }

        @Override
        public long now() {
            return now;
        }

        @Override
        public String account() {
            return account;
        }

        @Override
        public String key() {
            return key;
        }

        @Override
        public String mark(String sql) {
            return mark;
        }

        @Override
        public Backups.Copy copy(String sql) throws Exception {
            if (breaks != null) throw breaks;
            Files.write(copy.toPath(), database("the logbook " + mark));
            whileCopying.run();
            return new Backups.Copy(copy, mark);
        }

        @Override
        public void discard() {
            copy.delete();
        }

        @Override
        public File sealed() {
            return new File(folder.getRoot(), "sealed");
        }

        @Override
        public Answer send(String method, String path, Map<String, String> headers, Homelab.Body body)
            throws Backups.Refused, IOException {
            if (refuses != null) throw new Backups.Refused(refuses);
            calls.add(method + " " + path);
            try {
                if (method.equals("POST")) return post(headers, body);
                if (method.equals("DELETE")) return new Answer(stored.remove(path.substring(path.lastIndexOf('/') + 1)) ? 204 : 404, "");
                if (list != null) return new Answer(200, list);
                JSONArray all = new JSONArray();
                for (int at = stored.size() - 1; at >= 0; at--) all.put(described(stored.get(at), 1, ""));
                return new Answer(200, new JSONObject().put("backups", all).toString());
            } catch (Exception impossible) {
                throw new AssertionError(impossible);
            }
        }

        private Answer post(Map<String, String> headers, Homelab.Body from) throws Exception {
            ByteArrayOutputStream received = new ByteArrayOutputStream();
            from.writeTo(received);
            assertEquals(from.size(), received.size());
            String sha256 = Backups.hexadecimal(MessageDigest.getInstance("SHA-256").digest(received.toByteArray()));
            assertEquals(sha256, headers.get("Chalker-Backup-Sha256"));
            if (status != 201) return new Answer(status, "");
            if (damages) return new Answer(201, described("cut", received.size() - 1, sha256).toString());
            body = received.toByteArray();
            String id = "backup-" + calls.size();
            stored.add(id);
            return new Answer(201, described(id, received.size(), sha256).toString());
        }

        private JSONObject described(String id, long size, String sha256) throws Exception {
            return new JSONObject()
                .put("id", id)
                .put("receivedAt", Instant.ofEpochMilli(now).toString().replace("Z", "+00:00"))
                .put("size", size)
                .put("sha256", sha256);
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

package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

import java.io.ByteArrayInputStream;
import java.io.File;
import java.io.FileNotFoundException;
import java.io.IOException;
import java.io.InputStream;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.MessageDigest;
import java.util.Arrays;
import java.util.Random;
import java.util.zip.CRC32;
import org.junit.Before;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

public class BackupFileTest {

    private static final String KEY = "7Q4MX2KD9TRP0AHW6BVN3CE2";
    private static final String OTHER_KEY = "7Q4MX2KD9TRP0AHW6BVN3CF3";
    private static final int HEADER = 52;
    private static final int SEGMENT = 1 << 20;

    @Rule
    public final TemporaryFolder folder = new TemporaryFolder();

    private File backup;
    private File restored;

    @Before
    public void files() {
        backup = new File(folder.getRoot(), "chalker.backup");
        restored = new File(folder.getRoot(), "restored.db");
    }

    /** Bytes that do not compress, so that the backup has several segments, with a version where SQLite has it. */
    private static byte[] database(int size, int schema) {
        byte[] bytes = new byte[size];
        new Random(1).nextBytes(bytes);
        ByteBuffer.wrap(bytes).putInt(60, schema);
        return bytes;
    }

    private byte[] sealed(byte[] database) throws Exception {
        File file = folder.newFile();
        Files.write(file.toPath(), database);
        byte[] sha256 = BackupFile.seal(file, KEY, backup);
        byte[] made = Files.readAllBytes(backup.toPath());
        assertArrayEquals(MessageDigest.getInstance("SHA-256").digest(made), sha256);
        return made;
    }

    private byte[] opened(byte[] file, String key, int newest) throws Exception {
        BackupFile.open(new ByteArrayInputStream(file), key, newest, restored);
        return Files.readAllBytes(restored.toPath());
    }

    private void refused(String why, BackupFile.Problem problem, byte[] file, String key, int newest) {
        BackupFile.Refused refused = assertThrows(why, BackupFile.Refused.class, () -> opened(file, key, newest));
        assertEquals(why, problem, refused.problem);
        assertFalse(why, restored.exists());
    }

    private static byte[] changed(byte[] file, int place) {
        byte[] other = file.clone();
        other[place] ^= 1;
        return other;
    }

    @Test
    public void givesBackTheDatabase() throws Exception {
        for (int size : new int[] { 64, 4096, SEGMENT - HEADER, SEGMENT, 3 * SEGMENT + 5 }) {
            byte[] database = database(size, 7);
            assertArrayEquals(database, opened(sealed(database), KEY, 7));
        }
        assertEquals(7, ByteBuffer.wrap(sealed(database(64, 7))).getInt(12));
    }

    @Test
    public void neverMakesTheSameFileTwice() throws Exception {
        byte[] database = database(4096, 1);
        byte[] one = sealed(database);
        byte[] other = sealed(database);
        assertFalse(Arrays.equals(Arrays.copyOfRange(one, 16, 48), Arrays.copyOfRange(other, 16, 48)));
        assertFalse(Arrays.equals(Arrays.copyOfRange(one, HEADER, 200), Arrays.copyOfRange(other, HEADER, 200)));
    }

    @Test
    public void refusesAnotherKey() throws Exception {
        refused("another key", BackupFile.Problem.WRONG_KEY, sealed(database(4096, 1)), OTHER_KEY, 1);
    }

    @Test
    public void takesNothingElseThanARecoveryKey() throws Exception {
        byte[] file = sealed(database(4096, 1));
        for (String key : new String[] { "", KEY.substring(1), KEY + "0", KEY.toLowerCase(), KEY.replace('Q', 'U'), KEY.replace('Q', 'é') }) {
            assertThrows(IllegalArgumentException.class, () -> BackupFile.seal(backup, key, new File(folder.getRoot(), "other")));
            assertThrows(IllegalArgumentException.class, () -> opened(file, key, 1));
        }
    }

    @Test
    public void refusesALaterVersion() throws Exception {
        byte[] file = sealed(database(4096, 8));
        refused("later schema", BackupFile.Problem.NEWER, file, KEY, 7);
        refused("later schema, before the key", BackupFile.Problem.NEWER, file, OTHER_KEY, 7);
        ByteBuffer.wrap(file).putInt(8, 2);
        refused("later format", BackupFile.Problem.NEWER, file, KEY, 8);
        refused("later format, shorter", BackupFile.Problem.NEWER, Arrays.copyOf(file, 12), KEY, 8);
    }

    @Test
    public void refusesWhatIsNoBackup() {
        for (String text : new String[] { "", "Chalk", "SQLite format 3\0 and more", "{\"sessions\":[]}" }) {
            refused(text, BackupFile.Problem.NOT_A_BACKUP, text.getBytes(StandardCharsets.US_ASCII), KEY, 1);
        }
    }

    @Test
    public void refusesADamagedHeader() throws Exception {
        byte[] file = sealed(database(4096, 1));
        for (int place = 0; place < HEADER; place++) {
            BackupFile.Problem problem = place < 8 ? BackupFile.Problem.NOT_A_BACKUP
                // Nothing of a later format is known, not even a checksum: this one says to update the app.
                : place < 11 ? BackupFile.Problem.NEWER
                : BackupFile.Problem.DAMAGED;
            refused("byte " + place, problem, changed(file, place), KEY, 1);
        }
    }

    @Test
    public void authenticatesTheHeader() throws Exception {
        byte[] file = sealed(database(4096, 5));
        ByteBuffer header = ByteBuffer.wrap(file);
        header.putInt(12, 4); // made older on purpose, with the right checksum
        CRC32 crc = new CRC32();
        crc.update(file, 0, HEADER - 4);
        header.putInt(HEADER - 4, (int) crc.getValue());
        refused("another schema", BackupFile.Problem.DAMAGED, file, KEY, 5);
    }

    @Test
    public void refusesADamagedOrCutFile() throws Exception {
        byte[] file = sealed(database(2 * SEGMENT + 1000, 1));
        assertTrue(file.length > HEADER + 2 * SEGMENT);
        for (int place = HEADER; place < file.length; place += 65_521) {
            refused("byte " + place, BackupFile.Problem.DAMAGED, changed(file, place), KEY, 1);
        }
        refused("last byte", BackupFile.Problem.DAMAGED, changed(file, file.length - 1), KEY, 1);
        for (int length : new int[] {
            8, 11, 12, HEADER - 1, HEADER, HEADER + 1, HEADER + 40, HEADER + 56, 5000,
            HEADER + SEGMENT - 1, HEADER + SEGMENT, HEADER + SEGMENT + 1, HEADER + 2 * SEGMENT, file.length - 1,
        }) {
            refused("cut at " + length, BackupFile.Problem.DAMAGED, Arrays.copyOf(file, length), KEY, 1);
        }
        refused("longer", BackupFile.Problem.DAMAGED, Arrays.copyOf(file, file.length + 1), KEY, 1);
        byte[] swapped = file.clone();
        System.arraycopy(file, HEADER + SEGMENT, swapped, HEADER + SEGMENT - 1000, 1000);
        refused("moved", BackupFile.Problem.DAMAGED, swapped, KEY, 1);
    }

    @Test
    public void aFailureKeepsTheFormerFile() throws Exception {
        byte[] former = sealed(database(4096, 1));
        assertThrows(FileNotFoundException.class, () -> BackupFile.seal(new File(folder.getRoot(), "none"), KEY, backup));
        assertArrayEquals(former, Files.readAllBytes(backup.toPath()));
        assertFalse(new File(folder.getRoot(), "chalker.backup.partial").exists());
    }

    @Test
    public void aFullDiskIsNoDamage() throws Exception {
        byte[] file = sealed(database(4096, 1));
        File nowhere = new File(folder.getRoot(), "missing/restored.db");
        assertThrows(IOException.class, () -> BackupFile.open(new ByteArrayInputStream(file), KEY, 1, nowhere));
    }

    /** Every published format stays readable: this file is never made again (docs/reference/backup-file.md). */
    @Test
    public void readsThePublishedFormat() throws Exception {
        try (InputStream file = Files.newInputStream(new File("../../tests/backup/published/001.backup").toPath())) {
            BackupFile.open(file, KEY, 1, restored);
        }
        assertEquals(
            "23e0a46303ac98ffe6b7f64b4e50a1d978d14e5ae01b06dea983cc5cb2ab95b3",
            hexadecimal(MessageDigest.getInstance("SHA-256").digest(Files.readAllBytes(restored.toPath())))
        );
    }

    private static String hexadecimal(byte[] bytes) {
        StringBuilder text = new StringBuilder();
        for (byte one : bytes) text.append(String.format("%02x", one));
        return text.toString();
    }
}

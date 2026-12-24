package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertThrows;

import java.io.ByteArrayInputStream;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.file.Files;
import java.security.MessageDigest;
import java.util.Arrays;
import java.util.Random;
import org.junit.Before;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

public class BackupDownloadTest {

    @Rule
    public final TemporaryFolder folder = new TemporaryFolder();

    private final byte[] backup = new byte[300_000];
    private String sha256;
    private File into;

    @Before
    public void prepare() throws Exception {
        new Random(1).nextBytes(backup);
        sha256 = Backups.hexadecimal(MessageDigest.getInstance("SHA-256").digest(backup));
        into = new File(folder.getRoot(), "received");
        Files.write(into.toPath(), new byte[] { 1 }); // the one before
    }

    @Test
    public void whatComesWholeIsKept() throws Exception {
        long[] last = new long[2];
        new BackupDownload().receive(() -> answer(200, new ByteArrayInputStream(backup)), backup.length, sha256, into, (done, total) -> {
            last[0] = done;
            last[1] = total;
        });
        assertArrayEquals(backup, Files.readAllBytes(into.toPath()));
        assertArrayEquals(new long[] { backup.length, backup.length }, last);
    }

    @Test
    public void whatIsCutLeavesNothing() {
        assertEquals("cut", refusal(200, new ByteArrayInputStream(Arrays.copyOf(backup, 200_000))));
        assertEquals("cut", refusal(200, new ByteArrayInputStream(Arrays.copyOf(backup, 300_001))));
        assertEquals("cut", refusal(200, new InputStream() {
            @Override
            public int read() throws IOException {
                throw new IOException("The network is gone");
            }
        }));
    }

    @Test
    public void otherBytesAreADamagedOne() {
        byte[] other = backup.clone();
        other[1000] ^= 1;
        into.delete();
        BackupFile.Refused refused = assertThrows(BackupFile.Refused.class, () -> receive(new BackupDownload(), 200, new ByteArrayInputStream(other)));
        assertEquals(BackupFile.Problem.DAMAGED, refused.problem);
        assertFalse(into.exists());
    }

    @Test
    public void oneThatWentSaysSo() {
        assertEquals("gone", refusal(404, null));
        assertEquals("unavailable", refusal(429, null));
    }

    @Test
    public void oneThatIsStoppedLeavesNothing() {
        BackupDownload download = new BackupDownload();
        InputStream slow = new ByteArrayInputStream(backup) {
            @Override
            public synchronized int read(byte[] some, int from, int size) {
                download.stop();
                return super.read(some, from, size);
            }
        };
        assertEquals("cut", assertThrows(Backups.Refused.class, () -> receive(download, 200, slow)).problem.code);
        assertFalse(into.exists());
        assertEquals("cut", assertThrows(Backups.Refused.class, () -> receive(download, 200, null)).problem.code);
    }

    private String refusal(int status, InputStream body) {
        String code = assertThrows(Backups.Refused.class, () -> receive(new BackupDownload(), status, body)).problem.code;
        assertFalse(into.exists());
        return code;
    }

    private void receive(BackupDownload download, int status, InputStream body) throws Exception {
        download.receive(() -> answer(status, body), backup.length, sha256, into, (done, total) -> {});
    }

    private static HttpURLConnection answer(int status, InputStream body) throws IOException {
        return new HttpURLConnection(new URL("https://chalker.example/")) {
            @Override
            public int getResponseCode() {
                return status;
            }

            @Override
            public InputStream getInputStream() {
                return body;
            }

            @Override
            public void disconnect() {}

            @Override
            public boolean usingProxy() {
                return false;
            }

            @Override
            public void connect() {}
        };
    }
}

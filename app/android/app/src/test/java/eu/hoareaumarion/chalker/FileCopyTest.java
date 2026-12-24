package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.util.Arrays;
import java.util.Random;
import org.junit.Test;

public class FileCopyTest {

    private final byte[] made = new byte[200_000];

    public FileCopyTest() {
        new Random(1).nextBytes(made);
    }

    @Test
    public void whatIsReadBackIsWhatWasWritten() throws IOException {
        ByteArrayOutputStream file = new ByteArrayOutputStream();
        FileCopy.Writing writing = new FileCopy.Writing(file);
        FileCopy.copy(new ByteArrayInputStream(made), writing, () -> false);
        assertArrayEquals(made, file.toByteArray());
        writing.check(new ByteArrayInputStream(file.toByteArray()));
    }

    @Test
    public void aCutOrChangedFileIsNotWhole() throws IOException {
        FileCopy.Writing writing = new FileCopy.Writing(new ByteArrayOutputStream());
        FileCopy.copy(new ByteArrayInputStream(made), writing, () -> false);
        assertThrows(IOException.class, () -> writing.check(new ByteArrayInputStream(Arrays.copyOf(made, made.length - 1))));
    }

    @Test
    public void aStoppedCopyEnds() {
        FileCopy.Writing writing = new FileCopy.Writing(new ByteArrayOutputStream());
        assertThrows(IOException.class, () -> FileCopy.copy(new ByteArrayInputStream(made), writing, () -> true));
    }

    @Test
    public void aFileThatWasNotOpenedIsDeletedOnlyWhenItIsReadEmpty() {
        assertTrue(FileCopy.mayDelete(false, () -> new ByteArrayInputStream(new byte[0])));
        assertFalse(FileCopy.mayDelete(false, () -> new ByteArrayInputStream(made)));
        // Unknown: it stays.
        assertFalse(FileCopy.mayDelete(false, () -> null));
        assertFalse(
            FileCopy.mayDelete(false, () -> {
                throw new IOException("gone");
            })
        );
        assertFalse(
            FileCopy.mayDelete(false, () -> {
                throw new SecurityException("no access");
            })
        );
    }

    @Test
    public void aFileThatWasOpenedForWritingIsDeleted() {
        assertTrue(FileCopy.mayDelete(true, () -> new ByteArrayInputStream(made)));
    }

    @Test
    public void onlyABackupStartsAsOne() throws IOException {
        assertTrue(BackupFile.startsAsBackup(new ByteArrayInputStream("Chalker\0and more".getBytes("US-ASCII"))));
        assertFalse(BackupFile.startsAsBackup(new ByteArrayInputStream("Chalker".getBytes("US-ASCII"))));
        assertFalse(BackupFile.startsAsBackup(new ByteArrayInputStream("{\"format\": 1}".getBytes("US-ASCII"))));
    }
}

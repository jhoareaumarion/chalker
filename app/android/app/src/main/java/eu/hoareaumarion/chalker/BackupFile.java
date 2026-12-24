package eu.hoareaumarion.chalker;

import com.google.crypto.tink.StreamingAead;
import com.google.crypto.tink.subtle.AesGcmHkdfStreaming;
import com.google.crypto.tink.subtle.Hkdf;
import java.io.DataInputStream;
import java.io.EOFException;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.io.RandomAccessFile;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.security.DigestOutputStream;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.Arrays;
import java.util.zip.CRC32;
import java.util.zip.DeflaterOutputStream;
import java.util.zip.Inflater;
import java.util.zip.InflaterInputStream;

/**
 * The file of a backup: a database, compressed then encrypted, that only the recovery key opens. Its format is in
 * docs/reference/backup-file.md, and what is published of it never changes. It needs no screen, and nothing here is ever
 * written to the log.
 */
final class BackupFile {

    static final int FORMAT = 1;

    /** Why a file is not opened. The names are those of src/backup/backup.ts. */
    enum Problem {
        NOT_A_BACKUP("not-a-backup"),
        NEWER("newer"),
        DAMAGED("damaged"),
        WRONG_KEY("wrong-key");

        final String code;

        Problem(String code) {
            this.code = code;
        }
    }

    static final class Refused extends Exception {

        final Problem problem;

        Refused(Problem problem) {
            super(problem.code);
            this.problem = problem;
        }
    }

    private static final byte[] MAGIC = "Chalker\0".getBytes(StandardCharsets.US_ASCII);
    private static final int SALT = 16;
    private static final int CHECK = 16;
    private static final int HEADER = MAGIC.length + 4 + 4 + SALT + CHECK + 4;
    private static final String HASH = "HmacSha256";
    private static final byte[] PURPOSE = "chalker-backup-1".getBytes(StandardCharsets.US_ASCII);
    private static final int KEY = 32;
    private static final int SEGMENT = 1 << 20;

    private BackupFile() {}

    /**
     * Writes the backup of a database that nobody changes meanwhile. The former file stays until the new one is whole.
     *
     * @return the SHA-256 of the file
     */
    static synchronized byte[] seal(File database, String recoveryKey, File backup) throws IOException, GeneralSecurityException {
        byte[] salt = new byte[SALT];
        new SecureRandom().nextBytes(salt);
        Keys keys = new Keys(recoveryKey, salt);
        byte[] header = header(schemaOf(database), salt, keys.check);
        MessageDigest sha256 = MessageDigest.getInstance("SHA-256");
        File partial = new File(backup.getPath() + ".partial");
        try {
            try (InputStream from = new FileInputStream(database); FileOutputStream file = new FileOutputStream(partial)) {
                OutputStream onDisk = new DigestOutputStream(file, sha256) {
                    @Override
                    public void close() {} // the file is closed below, once it is on the disk
                };
                onDisk.write(header);
                try (OutputStream to = new DeflaterOutputStream(keys.cipher.newEncryptingStream(onDisk, header))) {
                    byte[] some = new byte[1 << 16];
                    for (int read; (read = from.read(some)) != -1; ) to.write(some, 0, read);
                }
                file.getFD().sync();
            }
            if (!partial.renameTo(backup)) throw new IOException("The backup could not take its name");
        } finally {
            partial.delete(); // only there after a failure
        }
        return sha256.digest();
    }

    /** Writes the database of a backup, whole and authentic, or nothing. */
    static void open(InputStream backup, String recoveryKey, int newestSchema, File database)
        throws IOException, GeneralSecurityException, Refused {
        byte[] header = readHeader(backup);
        ByteBuffer fields = ByteBuffer.wrap(header);
        fields.position(MAGIC.length + 4);
        if (Integer.compareUnsigned(fields.getInt(), newestSchema) > 0) throw new Refused(Problem.NEWER);
        byte[] salt = new byte[SALT];
        fields.get(salt);
        byte[] check = new byte[CHECK];
        fields.get(check);
        Keys keys = new Keys(recoveryKey, salt);
        if (!MessageDigest.isEqual(check, keys.check)) throw new Refused(Problem.WRONG_KEY);

        boolean whole = false;
        Inflater inflater = new Inflater();
        try (OutputStream to = new FileOutputStream(database)) {
            InputStream decrypted = keys.cipher.newDecryptingStream(backup, header);
            InputStream from = new InflaterInputStream(decrypted, inflater, 1 << 16);
            byte[] some = new byte[1 << 16];
            for (int read; (read = readOrRefuse(from, some)) != -1; ) to.write(some, 0, read);
            // The compressed data can end before the file does: only its last segment says that nothing was cut.
            if (readOrRefuse(decrypted, some) != -1) throw new Refused(Problem.DAMAGED);
            whole = true;
        } finally {
            inflater.end();
            if (!whole) database.delete();
        }
    }

    /** Apart from the writing, whose failures, a full disk, say nothing of the backup. */
    private static int readOrRefuse(InputStream from, byte[] some) throws Refused {
        try {
            return from.read(some);
        } catch (IOException damaged) {
            throw new Refused(Problem.DAMAGED);
        }
    }

    /** Whether a file starts as a backup does, before it is copied whole: the rest is for {@link #open}. */
    static boolean startsAsBackup(InputStream file) throws IOException {
        byte[] first = new byte[MAGIC.length];
        try {
            new DataInputStream(file).readFully(first);
        } catch (EOFException tooShort) {
            return false;
        }
        return Arrays.equals(first, MAGIC);
    }

    private static byte[] header(int schema, byte[] salt, byte[] check) {
        ByteBuffer header = ByteBuffer.allocate(HEADER);
        header.put(MAGIC).putInt(FORMAT).putInt(schema).put(salt).put(check);
        return header.putInt(checksum(header.array())).array();
    }

    private static int checksum(byte[] header) {
        CRC32 crc = new CRC32();
        crc.update(header, 0, HEADER - 4);
        return (int) crc.getValue();
    }

    private static byte[] readHeader(InputStream backup) throws IOException, Refused {
        DataInputStream in = new DataInputStream(backup); // reads no further than asked
        byte[] header = new byte[HEADER];
        try {
            in.readFully(header, 0, MAGIC.length);
        } catch (EOFException tooShort) {
            throw new Refused(Problem.NOT_A_BACKUP);
        }
        if (!Arrays.equals(Arrays.copyOf(header, MAGIC.length), MAGIC)) throw new Refused(Problem.NOT_A_BACKUP);
        ByteBuffer fields = ByteBuffer.wrap(header);
        try {
            in.readFully(header, MAGIC.length, 4);
            // What follows is this format's own.
            if (Integer.compareUnsigned(fields.getInt(MAGIC.length), FORMAT) > 0) throw new Refused(Problem.NEWER);
            in.readFully(header, MAGIC.length + 4, HEADER - MAGIC.length - 4);
        } catch (EOFException cut) {
            throw new Refused(Problem.DAMAGED);
        }
        // Without it, a damaged salt would look like a wrong key.
        if (fields.getInt(HEADER - 4) != checksum(header) || fields.getInt(MAGIC.length) != FORMAT) throw new Refused(Problem.DAMAGED);
        return header;
    }

    /** The `user_version` of a database, where the format of SQLite has it. */
    private static int schemaOf(File database) throws IOException {
        try (RandomAccessFile file = new RandomAccessFile(database, "r")) {
            file.seek(60);
            return file.readInt();
        }
    }

    /** What the recovery key gives for one file. It is random and long: a slow derivation would add nothing. */
    private static final class Keys {

        final StreamingAead cipher;
        /** In the header: tells a wrong key from a damaged file, and says nothing of the key. */
        final byte[] check;

        Keys(String recoveryKey, byte[] salt) throws GeneralSecurityException {
            // An empty or cut key would make a file that others can open, or nobody.
            if (!recoveryKey.matches("[0-9A-HJKMNP-TV-Z]{24}")) throw new IllegalArgumentException("Not a recovery key");
            byte[] derived = Hkdf.computeHkdf(HASH, recoveryKey.getBytes(StandardCharsets.US_ASCII), salt, PURPOSE, KEY + CHECK);
            cipher = new AesGcmHkdfStreaming(Arrays.copyOf(derived, KEY), HASH, KEY, SEGMENT, 0);
            check = Arrays.copyOfRange(derived, KEY, KEY + CHECK);
        }
    }
}

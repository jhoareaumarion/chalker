package eu.hoareaumarion.chalker;

import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.function.BooleanSupplier;

/**
 * Writing a file where the athlete says, which belongs to another application: it is only announced as saved once what is
 * read back from it is what was written.
 */
final class FileCopy {

    /** Writes what it is given, and remembers it. */
    static final class Writing {

        private final OutputStream to;
        private final MessageDigest written = sha256();

        Writing(OutputStream to) {
            this.to = to;
        }

        void write(byte[] some, int length) throws IOException {
            to.write(some, 0, length);
            written.update(some, 0, length);
        }

        /** The stream has to be closed before. */
        void check(InputStream readBack) throws IOException {
            MessageDigest read = sha256();
            byte[] some = new byte[1 << 16];
            for (int length; (length = readBack.read(some)) != -1; ) read.update(some, 0, length);
            if (!MessageDigest.isEqual(written.digest(), read.digest())) throw new IOException("The file is not whole");
        }
    }

    private FileCopy() {}

    /** All of `from`, until `stopped`. */
    static void copy(InputStream from, Writing to, BooleanSupplier stopped) throws IOException {
        byte[] some = new byte[1 << 16];
        for (int length; (length = from.read(some)) != -1; ) {
            if (stopped.getAsBoolean()) throw new IOException("The copy was stopped");
            to.write(some, length);
        }
    }

    private static MessageDigest sha256() {
        try {
            return MessageDigest.getInstance("SHA-256");
        } catch (NoSuchAlgorithmException impossible) {
            throw new IllegalStateException(impossible);
        }
    }
}

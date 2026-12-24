package eu.hoareaumarion.chalker;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;

/** The file of a backup that the homelab has, received to restore it: whole and as it was sent, or nothing at all. */
final class BackupDownload {

    interface Open {
        HttpURLConnection open() throws Backups.Refused, IOException;
    }

    interface Progress {
        void at(long done, long total);
    }

    /** Between two figures of the progress, in nanoseconds. */
    private static final long STEP = 250_000_000;

    private HttpURLConnection connection;
    private boolean stopped;

    /** From another thread: what is being received fails, and is deleted. */
    void stop() {
        HttpURLConnection now;
        synchronized (this) {
            stopped = true;
            now = connection;
        }
        if (now != null) now.disconnect();
    }

    private synchronized boolean isStopped() {
        return stopped;
    }

    void receive(Open address, long size, String sha256, File into, Progress progress) throws Backups.Refused, BackupFile.Refused, IOException {
        boolean whole = false;
        HttpURLConnection mine = null;
        try {
            if (isStopped()) throw new Backups.Refused(Backups.Problem.CUT);
            progress.at(0, size);
            mine = address.open();
            synchronized (this) {
                connection = mine;
            }
            int status = mine.getResponseCode();
            if (status == 404) throw new Backups.Refused(Backups.Problem.GONE);
            if (status != 200) throw new Backups.Refused(Backups.Problem.UNAVAILABLE);
            String received = write(mine.getInputStream(), size, into, progress);
            // All of it came, and it is not what the phone sent: the homelab has a damaged one.
            if (!sha256.equalsIgnoreCase(received)) throw new BackupFile.Refused(BackupFile.Problem.DAMAGED);
            whole = true;
        } finally {
            if (mine != null) mine.disconnect();
            if (!whole) into.delete();
        }
    }

    private String write(InputStream from, long size, File into, Progress progress) throws Backups.Refused, IOException {
        MessageDigest digest;
        try {
            digest = MessageDigest.getInstance("SHA-256");
        } catch (NoSuchAlgorithmException impossible) {
            throw new IllegalStateException(impossible);
        }
        long done = 0;
        long told = System.nanoTime();
        try (FileOutputStream to = new FileOutputStream(into)) {
            byte[] some = new byte[1 << 16];
            for (int read; (read = readOrCut(from, some)) != -1; ) {
                done += read;
                if (isStopped() || done > size) throw new Backups.Refused(Backups.Problem.CUT);
                to.write(some, 0, read);
                digest.update(some, 0, read);
                if (System.nanoTime() - told < STEP) continue;
                told = System.nanoTime();
                progress.at(done, size);
            }
        }
        if (done < size) throw new Backups.Refused(Backups.Problem.CUT);
        progress.at(done, size);
        return Backups.hexadecimal(digest.digest());
    }

    /** Apart from the writing, whose failures, a full phone, say nothing of the network. */
    private static int readOrCut(InputStream from, byte[] some) throws Backups.Refused {
        try {
            return from.read(some);
        } catch (IOException cut) {
            throw new Backups.Refused(Backups.Problem.CUT);
        }
    }
}

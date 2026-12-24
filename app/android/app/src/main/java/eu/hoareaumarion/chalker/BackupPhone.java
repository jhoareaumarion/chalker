package eu.hoareaumarion.chalker;

import android.content.Context;
import android.content.SharedPreferences;
import android.database.Cursor;
import com.getcapacitor.JSObject;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.Map;
import net.zetetic.database.DatabaseErrorHandler;
import net.zetetic.database.sqlcipher.SQLiteDatabase;

/**
 * What {@link Backups} needs of Android. The database is read with SQLCipher, the library of the plugin that writes it:
 * the locks of two SQLite libraries on one file, in one process, would undo each other.
 */
final class BackupPhone implements Backups.Phone {

    /** As the plugin of the database names them; the first is NAME of src/storage/open.ts. */
    private static final String LOGBOOK = "chalkerSQLite.db";
    private static final String COPY = "chalker-sendingSQLite.db";
    private static final int LONGEST = 1 << 20;

    private static Backups shared;

    /** One for the app, whether a page or the worker asks. */
    static synchronized Backups backups(Context context) {
        if (shared == null) shared = new Backups(new BackupPhone(context.getApplicationContext()));
        return shared;
    }

    private final Context context;
    private final SharedPreferences kept;

    private BackupPhone(Context context) {
        this.context = context;
        kept = context.getSharedPreferences("chalker-backups", Context.MODE_PRIVATE);
    }

    @Override
    public long now() {
        return System.currentTimeMillis();
    }

    @Override
    public String account() {
        return Account.homelab(context).name();
    }

    @Override
    public String key() {
        return RecoveryKey.read(context);
    }

    @Override
    public String mark(String sql) {
        // Before the first opening of a page that knows how to ask.
        if (sql == null || !context.getDatabasePath(LOGBOOK).exists()) return null;
        try (SQLiteDatabase logbook = open(LOGBOOK)) {
            return markOf(logbook, sql);
        }
    }

    private static String markOf(SQLiteDatabase database, String sql) {
        try (Cursor row = database.rawQuery(sql, null)) {
            return row.moveToFirst() ? row.getString(0) : null;
        }
    }

    /**
     * By the page when it is on screen: its writes then wait for the copy. Otherwise by this connection, which nothing
     * disturbs; a page that opens meanwhile waits 2.5 seconds for it before it fails, far more than a copy lasts.
     */
    @Override
    public Backups.Copy copy(String sql) throws IOException {
        discard(); // cut, if the app was stopped while it was written
        File file = context.getDatabasePath(COPY);
        if (!Backup.copyByPage(file)) {
            discard(); // what the page began
            try (SQLiteDatabase logbook = open(LOGBOOK)) {
                logbook.execSQL("vacuum into ?", new Object[] { file.getPath() });
            }
        }
        try (SQLiteDatabase copy = open(COPY)) {
            try (Cursor check = copy.rawQuery("pragma quick_check", null)) {
                // Sent, a damaged one would take the place of a good one.
                if (!check.moveToFirst() || !"ok".equals(check.getString(0))) throw new IOException("The copy is damaged");
            }
            String mark = markOf(copy, sql);
            if (mark == null) throw new IOException("The copy is empty");
            return new Backups.Copy(file, mark);
        }
    }

    private SQLiteDatabase open(String name) {
        System.loadLibrary("sqlcipher");
        // Never made when it is not there, and never deleted when it is damaged, which is what Android does by itself.
        DatabaseErrorHandler leaveIt = (database, error) -> {};
        int how = SQLiteDatabase.OPEN_READWRITE | SQLiteDatabase.NO_LOCALIZED_COLLATORS;
        return SQLiteDatabase.openDatabase(context.getDatabasePath(name).getPath(), "", null, how, leaveIt, null);
    }

    @Override
    public void discard() {
        context.deleteDatabase(COPY);
    }

    @Override
    public File sealed() {
        return new File(context.getNoBackupFilesDir(), "chalker.sending");
    }

    @Override
    public Backups.Answer send(String method, String path, Map<String, String> headers, Homelab.Body body)
        throws Backups.Refused, IOException {
        HttpURLConnection connection = connect(context, method, path, headers, body);
        try {
            int status = connection.getResponseCode();
            InputStream answer = status < 400 ? connection.getInputStream() : connection.getErrorStream();
            return new Backups.Answer(status, answer == null ? "" : read(answer));
        } finally {
            connection.disconnect();
        }
    }

    /** The answer is open: the caller disconnects it. */
    static HttpURLConnection connect(Context context, String method, String path, Map<String, String> headers, Homelab.Body body)
        throws Backups.Refused, IOException {
        try {
            return Account.homelab(context).send(method, path, headers, body);
        } catch (Homelab.Refused refused) {
            throw new Backups.Refused(
                switch (refused.problem) {
                    case OFFLINE -> Backups.Problem.OFFLINE;
                    case SIGNED_OUT -> Backups.Problem.SIGNED_OUT;
                    case NOT_MEMBER, UNKNOWN_ATHLETE -> Backups.Problem.REFUSED;
                    case UNAVAILABLE -> Backups.Problem.UNAVAILABLE;
                }
            );
        }
    }

    private static String read(InputStream answer) throws IOException {
        byte[] all = new byte[8192];
        int size = 0;
        for (int more; (more = answer.read(all, size, all.length - size)) != -1; ) {
            size += more;
            if (size == LONGEST) throw new IOException("The answer is too long");
            if (size == all.length) all = Arrays.copyOf(all, 2 * size);
        }
        return new String(all, 0, size, StandardCharsets.UTF_8);
    }

    @Override
    public String read() {
        return kept.getString("state", null);
    }

    /** On the disk before anything else is said: the process may end at any time. */
    @Override
    public void write(String text) {
        kept.edit().putString("state", text).commit();
    }

    @Override
    public void changed() {
        Backup.tell("changed", null);
    }

    @Override
    public void progress(long done, long total) {
        Backup.tell("progress", new JSObject().put("done", done).put("total", total));
    }
}

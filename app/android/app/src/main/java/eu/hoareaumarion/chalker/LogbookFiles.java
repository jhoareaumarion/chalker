package eu.hoareaumarion.chalker;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.DocumentsContract;
import android.provider.OpenableColumns;
import android.system.Os;
import android.system.OsConstants;
import androidx.activity.result.ActivityResult;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.ActivityCallback;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/**
 * The files of the athlete's own (#1095), for src/files/: where Android's own window says, and nowhere else. A file that
 * was not saved whole is deleted, never one that was there and was not touched, and nothing of the logbook stays in the
 * folders of the app.
 */
@CapacitorPlugin(name = "LogbookFile")
public class LogbookFiles extends Plugin {

    /** One thing at a time, in the order asked. */
    private final ExecutorService thread = Executors.newSingleThreadExecutor();

    /** The file that the athlete made for what is being saved, until it is whole. */
    private Uri destination;
    private ParcelFileDescriptor opened;
    private OutputStream stream;
    private FileCopy.Writing writing;

    /** The one they chose to restore. */
    private volatile Uri source;
    private volatile boolean stopped;
    /** A window of Android that this run of the app opened. */
    private boolean asking;

    private interface Work {
        JSObject run() throws Exception;
    }

    @Override
    public void load() {
        // What a run of the app that was stopped left.
        thread.execute(this::deleteBackup);
    }

    @Override
    protected void handleOnDestroy() {
        thread.shutdown();
    }

    /** `kept`: this phone has a key that was checked or typed. `lost`: the backups are on, and Android lost theirs. */
    @PluginMethod
    public void key(PluginCall call) {
        run(call, () -> {
            boolean there = RecoveryKey.read(getContext()) != null;
            Backups backups = BackupPhone.backups(getContext());
            return new JSObject().put("kept", there && backups.keyUsed()).put("lost", !there && backups.isOn());
        });
    }

    // Saving.

    /** Android's window, where the athlete says where the file goes: it is made there, empty. */
    @PluginMethod
    public void chooseDestination(PluginCall call) {
        Intent where = new Intent(Intent.ACTION_CREATE_DOCUMENT)
            .addCategory(Intent.CATEGORY_OPENABLE)
            .setType(call.getString("type"))
            .putExtra(Intent.EXTRA_TITLE, call.getString("name"));
        ask(call, where, "destinationChosen");
    }

    @ActivityCallback
    private void destinationChosen(PluginCall call, ActivityResult result) {
        Uri chosen = chosen(result);
        boolean mine = asking;
        asking = false;
        thread.execute(() -> {
            // Android stopped the app while its window was open: nothing will be written there.
            if (call == null || !mine) {
                if (chosen != null) delete(chosen, false);
                if (call != null) call.resolve(new JSObject().put("chosen", false));
                return;
            }
            // The same file chosen again is not given up.
            if (chosen != null && chosen.equals(destination)) destination = null;
            giveUp();
            destination = chosen;
            call.resolve(new JSObject().put("chosen", chosen != null));
        });
    }

    /** A part of a text, after the ones before; with `last`, the file is whole. */
    @PluginMethod
    public void write(PluginCall call) {
        save(call, () -> {
            byte[] some = call.getString("text", "").getBytes(StandardCharsets.UTF_8);
            // As late as possible: what the file held is gone from here.
            if (writing == null) open();
            writing.write(some, some.length);
            return Boolean.TRUE.equals(call.getBoolean("last", false)) ? finish() : new JSObject();
        });
    }

    /** The backup that `Backup.make` has just made, which leaves the folder of the app. */
    @PluginMethod
    public void writeBackup(PluginCall call) {
        save(call, () -> {
            try (InputStream backup = new FileInputStream(backup())) {
                open();
                FileCopy.copy(backup, writing, () -> false);
                JSObject saved = finish();
                // A file is sealed with it: showing the key asks to unlock, and a restore keeps it.
                BackupPhone.backups(getContext()).keyIsNew(true);
                return saved;
            } finally {
                deleteBackup();
            }
        });
    }

    /** What was to be saved could not be made. */
    @PluginMethod
    public void discard(PluginCall call) {
        run(call, () -> {
            giveUp();
            deleteBackup();
            return new JSObject();
        });
    }

    private void open() throws IOException {
        if (destination == null) throw new IOException("No file was chosen");
        opened = getContext().getContentResolver().openFileDescriptor(destination, "wt");
        if (opened == null) throw new IOException("The file cannot be written");
        stream = new FileOutputStream(opened.getFileDescriptor());
        writing = new FileCopy.Writing(stream);
    }

    private JSObject finish() throws Exception {
        stream.flush();
        // A pipe to another application has nothing to sync.
        if (OsConstants.S_ISREG(Os.fstat(opened.getFileDescriptor()).st_mode)) Os.fsync(opened.getFileDescriptor());
        opened.close();
        try (InputStream file = getContext().getContentResolver().openInputStream(destination)) {
            if (file == null) throw new IOException("The file cannot be read back");
            writing.check(file);
        }
        String name = nameOf(destination);
        destination = null;
        opened = null;
        stream = null;
        writing = null;
        return new JSObject().put("name", name);
    }

    /** Deletes the file that is not whole, and leaves one that was not touched (FileCopy.mayDelete). */
    private void giveUp() {
        boolean written = opened != null;
        // Deleted while still open. Closing makes Android's Downloads write to its own database, which crashes it on a
        // full phone, and Android then stops whoever is asking it for something: here, to delete the file.
        if (destination != null) delete(destination, written);
        if (written) {
            try {
                opened.close();
            } catch (IOException gone) {
                // the file is deleted
            }
        }
        destination = null;
        opened = null;
        stream = null;
        writing = null;
    }

    private void delete(Uri file, boolean written) {
        if (!FileCopy.mayDelete(written, () -> getContext().getContentResolver().openInputStream(file))) return;
        try {
            DocumentsContract.deleteDocument(getContext().getContentResolver(), file);
        } catch (Exception refused) {
            // Not every application lets a file be deleted: it stays, and was never announced as saved.
        }
    }

    private String nameOf(Uri file) {
        String[] columns = { OpenableColumns.DISPLAY_NAME };
        try (Cursor found = getContext().getContentResolver().query(file, columns, null, null, null)) {
            if (found != null && found.moveToFirst()) return found.getString(0);
        }
        return null;
    }

    private File backup() {
        return new File(getContext().getNoBackupFilesDir(), "chalker.backup");
    }

    private void deleteBackup() {
        backup().delete();
        new File(backup().getPath() + ".partial").delete();
    }

    // Restoring.

    /** Android's window, where the athlete picks a backup that they kept. Refused when it is not one. */
    @PluginMethod
    public void chooseSource(PluginCall call) {
        ask(call, new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*"), "sourceChosen");
    }

    @ActivityCallback
    private void sourceChosen(PluginCall call, ActivityResult result) {
        asking = false;
        if (call == null) return; // the page was loaded again meanwhile
        Uri chosen = chosen(result);
        if (chosen == null) {
            call.resolve(new JSObject().put("chosen", false));
            return;
        }
        run(call, () -> {
            try (InputStream file = read(chosen)) {
                if (!BackupFile.startsAsBackup(file)) throw new BackupFile.Refused(BackupFile.Problem.NOT_A_BACKUP);
            }
            source = chosen;
            return new JSObject().put("chosen", true);
        });
    }

    /** Copies it where `Backup.open` reads it, in place of the one before. `Backup.remove` deletes it. */
    @PluginMethod
    public void receive(PluginCall call) {
        stopped = false;
        run(call, () -> {
            Uri chosen = source;
            if (chosen == null) throw new IOException("No file was chosen");
            File into = new File(getContext().getNoBackupFilesDir(), "chalker.received");
            boolean whole = false;
            try (InputStream from = read(chosen); FileOutputStream to = new FileOutputStream(into)) {
                FileCopy.copy(from, new FileCopy.Writing(to), () -> stopped);
                whole = true;
            } finally {
                if (!whole) into.delete();
            }
            return new JSObject().put("path", into.getPath());
        });
    }

    @PluginMethod
    public void stopReceiving(PluginCall call) {
        stopped = true;
        call.resolve();
    }

    private InputStream read(Uri file) throws IOException {
        InputStream stream = getContext().getContentResolver().openInputStream(file);
        if (stream == null) throw new IOException("The file cannot be read");
        return stream;
    }

    private void ask(PluginCall call, Intent window, String then) {
        try {
            asking = true;
            startActivityForResult(call, window, then);
        } catch (ActivityNotFoundException none) {
            asking = false;
            call.reject("No application keeps files");
        }
    }

    private static Uri chosen(ActivityResult result) {
        Intent answer = result.getData();
        return result.getResultCode() == Activity.RESULT_OK && answer != null ? answer.getData() : null;
    }

    /** As `run`, and a failure leaves no file. */
    private void save(PluginCall call, Work work) {
        run(call, () -> {
            boolean done = false;
            try {
                JSObject answer = work.run();
                done = true;
                return answer;
            } finally {
                if (!done) giveUp();
            }
        });
    }

    private void run(PluginCall call, Work work) {
        thread.execute(() -> {
            try {
                call.resolve(work.run());
            } catch (BackupFile.Refused refused) {
                call.reject(refused.getMessage(), refused.problem.code);
            } catch (Exception failure) {
                if (Backups.isFull(failure)) call.reject(failure.toString(), Backups.Problem.NO_ROOM.code);
                else call.reject(failure.toString());
            }
        });
    }
}

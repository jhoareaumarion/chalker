package eu.hoareaumarion.chalker;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.view.WindowManager;
import androidx.activity.result.ActivityResult;
import androidx.annotation.NonNull;
import androidx.biometric.BiometricManager;
import androidx.biometric.BiometricManager.Authenticators;
import androidx.biometric.BiometricPrompt;
import androidx.core.content.ContextCompat;
import com.getcapacitor.JSArray;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.ActivityCallback;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.util.Map;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.TimeoutException;

/**
 * The backups, for src/backup/: their files (backup.ts), those that are made on their own and the recovery key
 * (phone.ts).
 */
@CapacitorPlugin(name = "Backup")
public class Backup extends Plugin {

    /** How long the page may take to copy the database, which waits for the changes that came before. */
    private static final long COPY = 60;

    /** The page that is open, if there is one: the worker runs without. */
    private static volatile Backup page;

    /** The other plugins share one thread, which would wait for a large history. */
    private final ExecutorService thread = Executors.newSingleThreadExecutor();
    /** For what waits for the network, or for a backup that is being made. */
    private final ExecutorService threads = Executors.newCachedThreadPool();

    private volatile boolean onScreen;
    private volatile CompletableFuture<Boolean> copying;
    /** The recovery key, as long as the page shows it. */
    private volatile String shown;
    /** Of the process: a page that is made again stops what the one before received. */
    private static volatile BackupDownload receiving;
    /** A key is being typed. */
    private volatile boolean typed;

    private interface Work {
        JSObject run() throws Exception;
    }

    private Backups backups() {
        return BackupPhone.backups(getContext());
    }

    @Override
    public void load() {
        page = this;
    }

    @Override
    protected void handleOnStart() {
        onScreen = true;
        if (shown == null && !typed) secret(false, () -> {});
    }

    @Override
    protected void handleOnStop() {
        onScreen = false;
    }

    @Override
    protected void handleOnDestroy() {
        if (page == this) page = null;
        CompletableFuture<Boolean> waiting = copying;
        if (waiting != null) waiting.complete(false);
        thread.shutdown(); // what has started ends
        threads.shutdown();
    }

    // The files.

    @PluginMethod
    public void make(PluginCall call) {
        run(thread, call, () -> {
            File backup = new File(getContext().getNoBackupFilesDir(), "chalker.backup");
            String key = keyOf(call);
            byte[] sha256 = BackupFile.seal(new File(given(call, "database")), key, backup);
            return new JSObject()
                .put("path", backup.getPath())
                .put("size", backup.length())
                .put("sha256", Backups.hexadecimal(sha256))
                .put("format", BackupFile.FORMAT);
        });
    }

    @PluginMethod
    public void open(PluginCall call) {
        run(thread, call, () -> {
            int newest = call.getInt("newest", 0);
            String key = keyOf(call);
            try (InputStream backup = new FileInputStream(given(call, "path"))) {
                BackupFile.open(backup, key, newest, new File(given(call, "into")));
            }
            return new JSObject();
        });
    }

    /** The one that is given, or that of this phone with `kept`: the page is not given it, since seeing it asks to unlock. */
    private String keyOf(PluginCall call) throws Backups.Refused {
        String key = Boolean.TRUE.equals(call.getBoolean("kept", false)) ? RecoveryKey.read(getContext()) : given(call, "key");
        if (key == null) throw new Backups.Refused(Backups.Problem.NO_KEY);
        return key;
    }

    @PluginMethod
    public void remove(PluginCall call) {
        run(thread, call, () -> {
            File backup = new File(getContext().getNoBackupFilesDir(), "chalker.backup");
            for (File file : new File[] { backup, new File(backup.getPath() + ".partial"), received() }) {
                if (!file.delete() && file.exists()) throw new IOException("The backup could not be deleted");
            }
            return new JSObject();
        });
    }

    // One to restore (#1094).

    private File received() {
        return new File(getContext().getNoBackupFilesDir(), "chalker.received");
    }

    /** Those of the account that is signed in, whatever the backups of this phone are. */
    @PluginMethod
    public void restorable(PluginCall call) {
        run(threads, call, () -> {
            JSArray all = new JSArray();
            for (Backups.Stored one : backups().restorable()) all.put(described(one).put("sha256", one.sha256()));
            return new JSObject().put("backups", all);
        });
    }

    /** Downloads one, in place of the one before. What does not arrive whole is deleted. */
    @PluginMethod
    public void receive(PluginCall call) {
        BackupDownload mine = new BackupDownload();
        BackupDownload former = receiving;
        receiving = mine;
        if (former != null) former.stop();
        run(thread, call, () -> {
            String id = given(call, "id");
            if (!id.matches("[0-9A-Za-z-]{1,64}")) throw new IllegalArgumentException("Not an identifier");
            mine.receive(
                () -> BackupPhone.connect(getContext(), "GET", Backups.ADDRESS + "/" + id, Map.of(), null),
                call.getData().optLong("size"),
                given(call, "sha256"),
                received(),
                (done, total) -> tell("received", new JSObject().put("done", done).put("total", total))
            );
            return new JSObject().put("path", received().getPath());
        });
    }

    @PluginMethod
    public void stopReceiving(PluginCall call) {
        run(threads, call, () -> {
            BackupDownload now = receiving;
            if (now != null) now.stop();
            return new JSObject();
        });
    }

    /** The logbook is about to be replaced: `restored` or `notRestored` comes next. */
    @PluginMethod
    public void restoring(PluginCall call) {
        run(threads, call, () -> {
            backups().restoring(given(call, "account"), newest(call));
            return new JSObject();
        });
    }

    @PluginMethod
    public void notRestored(PluginCall call) {
        run(threads, call, () -> {
            backups().notRestored();
            return new JSObject();
        });
    }

    private Backups.Stored newest(PluginCall call) {
        return new Backups.Stored(given(call, "id"), given(call, "receivedAt"), call.getData().optLong("size"), null);
    }

    /**
     * The logbook of a backup is in place: they go on from this phone. With its own key when that has made backups, since
     * nothing else may open them; else with `key`, which was typed. A failure leaves the key as it was.
     */
    @PluginMethod
    public void restored(PluginCall call) {
        run(threads, call, () -> {
            String key = call.getString("key");
            String former = RecoveryKey.read(getContext());
            if (key == null && former == null) throw new Backups.Refused(Backups.Problem.NO_KEY);
            boolean own = key != null && former != null && !key.equals(former) && backups().keyUsed();
            boolean other = key != null && !key.equals(former) && !own;
            try {
                if (other && !RecoveryKey.write(getContext(), key)) throw new IOException("The key could not be kept");
                backups().restored(given(call, "account"), newest(call));
            } catch (Exception failure) {
                if (other && former == null) RecoveryKey.forget(getContext());
                else if (other) RecoveryKey.write(getContext(), former);
                backups().letGo();
                throw failure;
            }
            BackupWorker.everyNight(getContext());
            return state().put("ownKey", own);
        });
    }

    /** Backups leave from this phone again, and the other one pauses. */
    @PluginMethod
    public void takeOver(PluginCall call) {
        run(threads, call, () -> {
            backups().takeOver();
            BackupWorker.now(getContext());
            return state();
        });
    }

    /** The text of a file that the athlete chooses: that of « Fichier », where their key is. */
    @PluginMethod
    public void openKeyFile(PluginCall call) {
        Intent which = new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("text/plain");
        try {
            startActivityForResult(call, which, "readKeyFile");
        } catch (ActivityNotFoundException none) {
            call.reject("No application keeps files");
        }
    }

    @ActivityCallback
    private void readKeyFile(PluginCall call, ActivityResult result) {
        if (call == null) return; // the page was loaded again meanwhile
        Intent answer = result.getData();
        if (result.getResultCode() != Activity.RESULT_OK || answer == null || answer.getData() == null) {
            call.resolve(new JSObject());
            return;
        }
        run(threads, call, () -> {
            try (InputStream file = getContext().getContentResolver().openInputStream(answer.getData())) {
                if (file == null) throw new IOException("The file cannot be read");
                byte[] some = new byte[1024]; // a key and nothing else: a longer file is not one
                int size = 0;
                for (int read; size < some.length && (read = file.read(some, size, some.length - size)) != -1; ) size += read;
                return new JSObject().put("text", new String(some, 0, size, StandardCharsets.UTF_8));
            }
        });
    }

    // Those that are made on their own.

    static void tell(String event, JSObject data) {
        Backup open = page;
        if (open != null) open.notifyListeners(event, data == null ? new JSObject() : data);
    }

    /**
     * Asks the page for a copy of the database, when there is one on screen. False when there is none, or when it has no
     * database to copy.
     */
    static boolean copyByPage(File into) throws IOException {
        Backup open = page;
        // Android shows the app before its page listens: nobody would answer.
        if (open == null || !open.onScreen || !open.hasListeners("copy")) return false;
        CompletableFuture<Boolean> copy = new CompletableFuture<>();
        open.copying = copy;
        try {
            open.notifyListeners("copy", new JSObject().put("path", into.getPath()));
            return copy.get(COPY, TimeUnit.SECONDS);
        } catch (TimeoutException late) {
            throw new IOException("The page did not copy the database"); // it may still: not both at once
        } catch (InterruptedException | ExecutionException stopped) {
            throw new IOException(stopped);
        } finally {
            open.copying = null;
        }
    }

    @PluginMethod
    public void copied(PluginCall call) {
        CompletableFuture<Boolean> waiting = copying;
        if (waiting != null) waiting.complete(Boolean.TRUE.equals(call.getBoolean("done")));
        call.resolve();
    }

    /** Once, when the page opens. */
    @PluginMethod
    public void follow(PluginCall call) {
        run(threads, call, () -> {
            // What a page before this one showed, or was receiving.
            hide();
            BackupDownload former = receiving;
            if (former != null) former.stop();
            else received().delete();
            backups().follow(given(call, "mark"));
            if (backups().isOn()) {
                BackupWorker.everyNight(getContext());
                if (backups().isOverdue()) BackupWorker.soon(getContext());
            }
            return state();
        });
    }

    @PluginMethod
    public void state(PluginCall call) {
        run(threads, call, this::state);
    }

    private JSObject state() {
        Backups.View view = backups().view();
        JSObject state = new JSObject().put("on", view.on()).put("late", view.late()).put("ended", view.ended());
        if (view.owner() != null) state.put("owner", view.owner());
        if (view.last() != null) {
            JSObject last = described(view.last());
            if (view.mark() != null) last.put("mark", view.mark());
            state.put("last", last);
        }
        if (view.failed() != null) state.put("failed", view.failed().code);
        if (view.running()) state.put("running", new JSObject().put("done", view.done()).put("total", view.total()));
        return state;
    }

    private static JSObject described(Backups.Stored one) {
        return new JSObject().put("id", one.id()).put("receivedAt", one.receivedAt()).put("size", one.size());
    }

    @PluginMethod
    public void turnOn(PluginCall call) {
        run(threads, call, () -> {
            if (RecoveryKey.read(getContext()) == null) throw new Backups.Refused(Backups.Problem.NO_KEY);
            backups().turnOn(Boolean.TRUE.equals(call.getBoolean("again", false)));
            BackupWorker.everyNight(getContext());
            BackupWorker.now(getContext());
            return state();
        });
    }

    @PluginMethod
    public void turnOff(PluginCall call) {
        run(threads, call, () -> {
            backups().turnOff(Boolean.TRUE.equals(call.getBoolean("erase", false)));
            BackupWorker.never(getContext());
            return state();
        });
    }

    /**
     * The recovery key, and all that the backups keep on this phone (#1112), once they are off. Refused when the phone
     * still has the key.
     */
    @PluginMethod
    public void forget(PluginCall call) {
        run(threads, call, () -> {
            if (backups().isOn()) throw new IllegalStateException("They are on");
            hide();
            // First: a key that is still there must go on asking to unlock the phone.
            if (!RecoveryKey.forget(getContext())) throw new IOException("The key could not be forgotten");
            backups().forget();
            return new JSObject();
        });
    }

    @PluginMethod
    public void now(PluginCall call) {
        run(threads, call, () -> {
            BackupWorker.now(getContext());
            return new JSObject();
        });
    }

    /** What the homelab has, the last received first. */
    @PluginMethod
    public void list(PluginCall call) {
        run(threads, call, () -> {
            JSArray all = new JSArray();
            for (Backups.Stored one : backups().list()) all.put(described(one));
            return new JSObject().put("backups", all);
        });
    }

    // The recovery key.

    /**
     * The key of this phone, before the backups are turned on; `candidate` becomes it when there is none. One that has
     * already made a backup asks to unlock the phone.
     */
    @PluginMethod
    public void setUpKey(PluginCall call) {
        run(threads, call, () -> {
            String kept = RecoveryKey.read(getContext());
            if (kept != null && backups().keyUsed()) {
                unlock(call);
                return null;
            }
            if (kept == null) {
                kept = given(call, "candidate");
                if (!RecoveryKey.write(getContext(), kept)) throw new IOException("The key could not be kept");
                backups().keyIsNew(false);
            }
            show(call, kept);
            return null;
        });
    }

    /** The key again, once the phone is unlocked. */
    @PluginMethod
    public void showKey(PluginCall call) {
        run(threads, call, () -> {
            unlock(call);
            return null;
        });
    }

    /** The key that the athlete typed, in place of the one the phone lost. */
    @PluginMethod
    public void keepKey(PluginCall call) {
        run(threads, call, () -> {
            if (RecoveryKey.read(getContext()) != null) throw new IllegalStateException("There is a key"); // never replaced
            if (!RecoveryKey.write(getContext(), given(call, "key"))) throw new IOException("The key could not be kept");
            backups().keyIsNew(true);
            if (backups().isOn()) BackupWorker.now(getContext());
            return state();
        });
    }

    /** The page no longer shows it, nor asks for it. */
    @PluginMethod
    public void hideKey(PluginCall call) {
        hide();
        call.resolve();
    }

    /** What is typed in the page is a key: Android keeps no picture of it, nor the keyboard any memory. */
    @PluginMethod
    public void typeKey(PluginCall call) {
        typed = true;
        secret(true, call::resolve);
    }

    @PluginMethod
    public void copyKey(PluginCall call) {
        String key = shown;
        if (key == null) {
            call.reject("No key is shown");
            return;
        }
        RecoveryKey.copy(getContext(), key);
        call.resolve();
    }

    /** In a file, where the athlete says. */
    @PluginMethod
    public void saveKey(PluginCall call) {
        Intent where = new Intent(Intent.ACTION_CREATE_DOCUMENT)
            .addCategory(Intent.CATEGORY_OPENABLE)
            .setType("text/plain")
            .putExtra(Intent.EXTRA_TITLE, call.getString("name"));
        try {
            startActivityForResult(call, where, "saveKeyIn");
        } catch (ActivityNotFoundException none) {
            call.reject("No application keeps files");
        }
    }

    @ActivityCallback
    private void saveKeyIn(PluginCall call, ActivityResult result) {
        if (call == null) return; // the page was loaded again meanwhile
        Intent answer = result.getData();
        String key = shown;
        if (result.getResultCode() != Activity.RESULT_OK || answer == null || answer.getData() == null || key == null) {
            call.resolve(new JSObject().put("saved", false));
            return;
        }
        run(threads, call, () -> {
            try (OutputStream file = getContext().getContentResolver().openOutputStream(answer.getData(), "wt")) {
                if (file == null) throw new IOException("The file cannot be written");
                file.write((RecoveryKey.inGroups(key) + "\n").getBytes(StandardCharsets.US_ASCII));
            }
            return new JSObject().put("saved", true);
        });
    }

    private void unlock(PluginCall call) {
        int how = Authenticators.BIOMETRIC_WEAK | Authenticators.DEVICE_CREDENTIAL;
        int can = BiometricManager.from(getContext()).canAuthenticate(how);
        if (can == BiometricManager.BIOMETRIC_ERROR_NONE_ENROLLED || can == BiometricManager.BIOMETRIC_ERROR_NO_HARDWARE) {
            // A phone without a lock: there is nothing to ask, and the athlete may need their key.
            showKept(call);
            return;
        }
        BiometricPrompt.AuthenticationCallback answer = new BiometricPrompt.AuthenticationCallback() {
            @Override
            public void onAuthenticationSucceeded(@NonNull BiometricPrompt.AuthenticationResult result) {
                threads.execute(() -> showKept(call));
            }

            @Override
            public void onAuthenticationError(int code, @NonNull CharSequence message) {
                call.reject("The phone stayed locked", "locked");
            }
        };
        getActivity().runOnUiThread(() ->
            new BiometricPrompt(getActivity(), ContextCompat.getMainExecutor(getContext()), answer).authenticate(
                new BiometricPrompt.PromptInfo.Builder()
                    .setTitle(call.getString("title", ""))
                    .setAllowedAuthenticators(how)
                    .build()
            )
        );
    }

    private void showKept(PluginCall call) {
        String key = RecoveryKey.read(getContext());
        if (key == null) call.reject(Backups.Problem.NO_KEY.code, Backups.Problem.NO_KEY.code);
        else show(call, key);
    }

    /** Given to the page once Android no longer takes pictures of the window. */
    private void show(PluginCall call, String key) {
        shown = key;
        secret(true, () -> call.resolve(new JSObject().put("key", key)));
    }

    private void hide() {
        shown = null;
        typed = false;
        // Behind, Android may still take its picture for the recent apps: it is allowed again when the app comes back.
        if (onScreen) secret(false, () -> {});
    }

    private void secret(boolean secret, Runnable then) {
        getActivity().runOnUiThread(() -> {
            ChalkerWebView.typesSecrets = secret;
            if (secret) getActivity().getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
            else getActivity().getWindow().clearFlags(WindowManager.LayoutParams.FLAG_SECURE);
            then.run();
        });
    }

    /** Nothing to answer yet when the work gives null. */
    private void run(ExecutorService on, PluginCall call, Work work) {
        on.execute(() -> {
            try {
                JSObject answer = work.run();
                if (answer != null) call.resolve(answer);
            } catch (BackupFile.Refused refused) {
                call.reject(refused.getMessage(), refused.problem.code);
            } catch (Backups.Refused refused) {
                call.reject(refused.problem.code, refused.problem.code);
            } catch (Exception failure) {
                if (Backups.isFull(failure)) call.reject(failure.toString(), Backups.Problem.NO_ROOM.code);
                else call.reject(failure.toString());
            }
        });
    }

    private static String given(PluginCall call, String name) {
        String value = call.getString(name);
        if (value == null) throw new IllegalArgumentException(name + " is missing");
        return value;
    }
}

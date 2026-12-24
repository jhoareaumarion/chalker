package eu.hoareaumarion.chalker;

import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/** The files of the backups, for src/backup/backup.ts. */
@CapacitorPlugin(name = "Backup")
public class Backup extends Plugin {

    /** The other plugins share one thread, which would wait for a large history. */
    private final ExecutorService thread = Executors.newSingleThreadExecutor();

    private interface Work {
        JSObject run() throws Exception;
    }

    @Override
    protected void handleOnDestroy() {
        thread.shutdown(); // what has started ends
    }

    @PluginMethod
    public void make(PluginCall call) {
        run(call, () -> {
            File backup = new File(getContext().getNoBackupFilesDir(), "chalker.backup");
            byte[] sha256 = BackupFile.seal(new File(given(call, "database")), given(call, "key"), backup);
            StringBuilder hexadecimal = new StringBuilder();
            for (byte one : sha256) hexadecimal.append(String.format("%02x", one));
            return new JSObject()
                .put("path", backup.getPath())
                .put("size", backup.length())
                .put("sha256", hexadecimal.toString())
                .put("format", BackupFile.FORMAT);
        });
    }

    @PluginMethod
    public void open(PluginCall call) {
        run(call, () -> {
            int newest = call.getInt("newest", 0);
            try (InputStream backup = new FileInputStream(given(call, "path"))) {
                BackupFile.open(backup, given(call, "key"), newest, new File(given(call, "into")));
            }
            return new JSObject();
        });
    }

    @PluginMethod
    public void remove(PluginCall call) {
        run(call, () -> {
            File backup = new File(getContext().getNoBackupFilesDir(), "chalker.backup");
            for (File file : new File[] { backup, new File(backup.getPath() + ".partial") }) {
                if (!file.delete() && file.exists()) throw new IOException("The backup could not be deleted");
            }
            return new JSObject();
        });
    }

    private void run(PluginCall call, Work work) {
        thread.execute(() -> {
            try {
                call.resolve(work.run());
            } catch (BackupFile.Refused refused) {
                call.reject(refused.getMessage(), refused.problem.code);
            } catch (Exception failure) {
                call.reject(failure.toString());
            }
        });
    }

    private static String given(PluginCall call, String name) {
        String value = call.getString(name);
        if (value == null) throw new IllegalArgumentException(name + " is missing");
        return value;
    }
}

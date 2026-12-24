package eu.hoareaumarion.chalker;

import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.io.File;

/**
 * Deletes a database of src/storage/android.ts, which has closed it. The plugin of the database opens it first, and so
 * never deletes one that was cut when the app was stopped: the next copy could not be made.
 */
@CapacitorPlugin(name = "DatabaseFile")
public class DatabaseFile extends Plugin {

    @PluginMethod
    public void remove(PluginCall call) {
        String name = call.getString("database") + "SQLite.db"; // as the plugin names it
        File file = getContext().getDatabasePath(name);
        getContext().deleteDatabase(name); // with its journal
        if (file.exists()) call.reject("The database could not be deleted");
        else call.resolve();
    }
}

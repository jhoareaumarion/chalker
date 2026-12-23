package eu.hoareaumarion.chalker;

import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.google.android.play.core.appupdate.AppUpdateManager;
import com.google.android.play.core.appupdate.AppUpdateOptions;
import com.google.android.play.core.install.InstallException;
import com.google.android.play.core.install.InstallStateUpdatedListener;
import com.google.android.play.core.install.model.AppUpdateType;

/**
 * Google Play's in-app updates, as Google gives them: what to do with them is in the page (app/src/update). Without
 * Google Play, or for an app installed from an APK, each call is refused with Google's code and nothing else happens.
 */
@CapacitorPlugin(name = "PlayUpdate")
public class PlayUpdate extends Plugin {

    private AppUpdateManager play;

    // Registered as long as the app is open: a download goes on while it is closed, and is found again.
    private final InstallStateUpdatedListener listener = state ->
        notifyListeners(
            "progress",
            progress(state.installStatus(), state.bytesDownloaded(), state.totalBytesToDownload()).put("error", state.installErrorCode())
        );

    @Override
    public void load() {
        play = UpdateManager.create(getActivity());
        play.registerListener(listener);
    }

    @Override
    protected void handleOnDestroy() {
        play.unregisterListener(listener);
    }

    @PluginMethod
    public void check(PluginCall call) {
        play
            .getAppUpdateInfo()
            .addOnSuccessListener(info ->
                call.resolve(
                    progress(info.installStatus(), info.bytesDownloaded(), info.totalBytesToDownload())
                        .put("error", 0)
                        .put("availability", info.updateAvailability())
                        .put("priority", info.updatePriority())
                        .put("flexible", info.isUpdateTypeAllowed(AppUpdateType.FLEXIBLE))
                )
            )
            .addOnFailureListener(error -> refuse(call, error));
    }

    @PluginMethod
    public void start(PluginCall call) {
        // Google Play gives a new answer for each window: it can be used once.
        play
            .getAppUpdateInfo()
            .onSuccessTask(info ->
                play.startUpdateFlow(info, getActivity(), AppUpdateOptions.defaultOptions(AppUpdateType.FLEXIBLE))
            )
            .addOnSuccessListener(answer -> call.resolve(new JSObject().put("answer", answer)))
            .addOnFailureListener(error -> refuse(call, error));
    }

    @PluginMethod
    public void restart(PluginCall call) {
        play
            .completeUpdate()
            .addOnSuccessListener(done -> call.resolve())
            .addOnFailureListener(error -> refuse(call, error));
    }

    private static JSObject progress(int status, long done, long total) {
        return new JSObject().put("status", status).put("done", done).put("total", total);
    }

    private static void refuse(PluginCall call, Exception error) {
        String code = error instanceof InstallException install ? String.valueOf(install.getErrorCode()) : null;
        call.reject(error.getMessage(), code);
    }
}

package eu.hoareaumarion.chalker;

import android.Manifest;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Build;
import android.provider.Settings;
import com.getcapacitor.JSObject;
import com.getcapacitor.PermissionState;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.getcapacitor.annotation.Permission;
import com.getcapacitor.annotation.PermissionCallback;

/**
 * The notification of the run being done, as the page asks for it (app/src/run/phone.ts): it gives the cards to
 * RunService, and gets the buttons that were pressed.
 */
@CapacitorPlugin(name = "RunTimer", permissions = @Permission(alias = "notifications", strings = Manifest.permission.POST_NOTIFICATIONS))
public class RunTimer extends Plugin {

    static final String PRESS = "eu.hoareaumarion.chalker.PRESS";
    private static final String ASKED = "asked";

    @Override
    public void load() {
        RunService.setPage(this);
        opened(getActivity().getIntent());
    }

    @Override
    protected void handleOnNewIntent(Intent intent) {
        opened(intent);
    }

    @Override
    protected void handleOnStart() {
        RunService.setVisible(getContext(), true);
    }

    @Override
    protected void handleOnStop() {
        RunService.setVisible(getContext(), false);
    }

    @Override
    protected void handleOnDestroy() {
        // Another activity may have opened already.
        if (RunService.page() == this) RunService.setPage(null);
    }

    /** A button that had to open the app, told once: reopened from the recent apps, the activity has its intent again. */
    private void opened(Intent intent) {
        if (intent == null || !PRESS.equals(intent.getAction()) || !intent.hasExtra("press")) return;
        if ((intent.getFlags() & Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY) == 0) pressed(intent);
        intent.removeExtra("press");
    }

    void pressed(Intent intent) {
        JSObject pressed = new JSObject()
            .put("run", intent.getStringExtra("run"))
            .put("key", intent.getStringExtra("key"))
            .put("press", intent.getStringExtra("press"))
            .put("at", System.currentTimeMillis());
        // Kept for a page that does not listen yet.
        notifyListeners("pressed", pressed, true);
    }

    @PluginMethod
    public void show(PluginCall call) {
        boolean again = Boolean.TRUE.equals(call.getBoolean("again", false));
        RunCards cards;
        try {
            cards = RunCards.read(call.getData().toString(), RunNotification.now() - System.currentTimeMillis());
        } catch (IllegalArgumentException error) {
            call.reject(error.getMessage(), error);
            return;
        }
        onMain(() -> {
            try {
                RunService.show(getContext(), cards, again);
                call.resolve();
            } catch (IllegalStateException | SecurityException error) {
                call.reject("Android does not start the service", error);
            }
        });
    }

    @PluginMethod
    public void leave(PluginCall call) {
        onMain(() -> {
            RunService.leave(getContext());
            call.resolve();
        });
    }

    @PluginMethod
    public void current(PluginCall call) {
        onMain(() -> {
            String run = RunService.current();
            call.resolve(new JSObject().put("run", run == null ? JSObject.NULL : run));
        });
    }

    private void onMain(Runnable action) {
        getBridge().executeOnMainThread(action);
    }

    @PluginMethod
    public void notifications(PluginCall call) {
        call.resolve(state());
    }

    @PluginMethod
    public void goWithout(PluginCall call) {
        markAsked();
        call.resolve();
    }

    @PluginMethod
    public void askNotifications(PluginCall call) {
        if (Build.VERSION.SDK_INT >= 33 && getPermissionState("notifications") != PermissionState.GRANTED) {
            call.getData().put("couldAsk", mayAskAgain());
            requestPermissionForAlias("notifications", call, "answered");
        } else {
            if (!RunNotification.allowed(getContext())) openSettings();
            call.resolve(state());
        }
    }

    /**
     * Android asks twice at most, and does not say which: it tells whether it would explain why, true between the two
     * refusals alone. Closed without an answer the first time, it is asked again at the next session.
     */
    @PermissionCallback
    private void answered(PluginCall call) {
        boolean isGranted = getPermissionState("notifications") == PermissionState.GRANTED;
        boolean wasNotShown = !isGranted && !mayAskAgain() && !call.getData().optBoolean("couldAsk");
        if (wasNotShown && asked()) openSettings();
        else if (!wasNotShown) markAsked();
        call.resolve(state());
    }

    private boolean mayAskAgain() {
        return Build.VERSION.SDK_INT >= 33 && getActivity().shouldShowRequestPermissionRationale(Manifest.permission.POST_NOTIFICATIONS);
    }

    private void openSettings() {
        getActivity().startActivity(
            new Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE, getContext().getPackageName())
        );
    }

    private SharedPreferences kept() {
        return getContext().getSharedPreferences("run", Context.MODE_PRIVATE);
    }

    private boolean asked() {
        return kept().getBoolean(ASKED, false);
    }

    private void markAsked() {
        kept().edit().putBoolean(ASKED, true).apply();
    }

    private JSObject state() {
        boolean isAllowed = RunNotification.allowed(getContext());
        return new JSObject().put("allowed", isAllowed).put("toAsk", !isAllowed && Build.VERSION.SDK_INT >= 33 && !asked());
    }
}

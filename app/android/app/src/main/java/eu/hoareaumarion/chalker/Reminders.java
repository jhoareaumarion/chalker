package eu.hoareaumarion.chalker;

import android.Manifest;
import android.content.Intent;
import android.os.Build;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.getcapacitor.annotation.Permission;
import com.getcapacitor.annotation.PermissionCallback;

/**
 * The reminders of the planned sessions, as the page asks for them (app/src/reminders). The permission to notify is
 * asked when the athlete turns them on, never before.
 */
@CapacitorPlugin(name = "Reminders", permissions = @Permission(alias = "notifications", strings = Manifest.permission.POST_NOTIFICATIONS))
public class Reminders extends Plugin {

    @Override
    public void load() {
        opened(getActivity().getIntent());
    }

    @Override
    protected void handleOnNewIntent(Intent intent) {
        opened(intent);
    }

    /** A tap on a notification, told to the page once, also when it is not listening yet. */
    private void opened(Intent intent) {
        if (intent == null || !ReminderCenter.OPEN.equals(intent.getAction())) return;
        String address = intent.getStringExtra(ReminderCenter.ADDRESS);
        intent.removeExtra(ReminderCenter.ADDRESS);
        // Reopened from the recent apps, the activity has the intent of the tap again.
        if (address == null || (intent.getFlags() & Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY) != 0) return;
        notifyListeners("opened", new JSObject().put("address", address), true);
    }

    @PluginMethod
    public void set(PluginCall call) {
        try {
            ReminderCenter.replace(getContext(), call.getData().toString());
            call.resolve();
        } catch (IllegalArgumentException error) {
            call.reject(error.getMessage(), error);
        }
    }

    @PluginMethod
    public void forget(PluginCall call) {
        ReminderCenter.forget(getContext());
        call.resolve(currentState());
    }

    @PluginMethod
    public void state(PluginCall call) {
        call.resolve(currentState());
    }

    @PluginMethod
    public void turnOn(PluginCall call) {
        ReminderCenter.channel(getContext(), call.getString("channel"));
        if (Build.VERSION.SDK_INT >= 33 && !ReminderCenter.allowed(getContext())) {
            requestPermissionForAlias("notifications", call, "answered");
        } else {
            answered(call);
        }
    }

    @PermissionCallback
    private void answered(PluginCall call) {
        ReminderCenter.markAsked(getContext());
        if (ReminderCenter.allowed(getContext())) ReminderCenter.setEnabled(getContext(), true);
        call.resolve(currentState());
    }

    @PluginMethod
    public void turnOff(PluginCall call) {
        ReminderCenter.setEnabled(getContext(), false);
        call.resolve(currentState());
    }

    /** A notification as those of the reminders, to see that they arrive; its tap opens `address`. */
    @PluginMethod
    public void test(PluginCall call) {
        if (!ReminderCenter.allowed(getContext())) {
            call.reject("Notifications are blocked");
            return;
        }
        ReminderCenter.show(getContext(), ReminderCenter.TEST, call.getString("title"), call.getString("body"), call.getString("address"));
        call.resolve();
    }

    private JSObject currentState() {
        boolean allowed = ReminderCenter.allowed(getContext());
        // Before Android 13 nothing is asked: not allowed is then the athlete's choice in the settings.
        boolean refused = Build.VERSION.SDK_INT < 33 || ReminderCenter.asked(getContext()) || ReminderCenter.enabled(getContext());
        String state = allowed ? (ReminderCenter.enabled(getContext()) ? "on" : "off") : refused ? "denied" : "off";
        return new JSObject().put("state", state);
    }
}

package eu.hoareaumarion.chalker;

import android.Manifest;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.database.Cursor;
import android.net.Uri;
import android.provider.CalendarContract.Calendars;
import android.provider.CalendarContract.Events;
import android.provider.Settings;
import com.getcapacitor.JSArray;
import com.getcapacitor.JSObject;
import com.getcapacitor.PermissionState;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.getcapacitor.annotation.Permission;
import com.getcapacitor.annotation.PermissionCallback;
import java.time.LocalDate;
import java.time.ZoneId;

/**
 * The classes that Peppy writes in a calendar of its own on this phone (ADR 0072, app/src/bookings). Nothing of the
 * other calendars is read, and nothing is ever written. The permission is asked when the athlete connects Peppy, never
 * before.
 */
@CapacitorPlugin(name = "PeppyCalendar", permissions = @Permission(alias = PeppyCalendar.CALENDAR, strings = Manifest.permission.READ_CALENDAR))
public class PeppyCalendar extends Plugin {

    static final String CALENDAR = "calendar";

    /** Whether the athlete connected Peppy: kept by the phone, as the calendar is its own. */
    private SharedPreferences kept() {
        return getContext().getSharedPreferences("peppy", Context.MODE_PRIVATE);
    }

    private boolean connected() {
        return kept().getBoolean("connected", false);
    }

    private boolean allowed() {
        return getPermissionState(CALENDAR) == PermissionState.GRANTED;
    }

    @PluginMethod
    public void state(PluginCall call) {
        call.resolve(new JSObject().put("connected", connected()));
    }

    @PluginMethod
    public void connect(PluginCall call) {
        if (allowed()) answered(call);
        else requestPermissionForAlias(CALENDAR, call, "answered");
    }

    @PermissionCallback
    private void answered(PluginCall call) {
        if (allowed() && !kept().edit().putBoolean("connected", true).commit()) {
            call.reject("The connection could not be kept");
            return;
        }
        boolean asks = getPermissionState(CALENDAR) != PermissionState.DENIED;
        call.resolve(new JSObject().put("connected", connected()).put("asks", asks));
    }

    @PluginMethod
    public void disconnect(PluginCall call) {
        if (kept().edit().clear().commit()) call.resolve();
        else call.reject("The connection could not be forgotten");
    }

    /** The page of Chalker in the settings of Android, where a permission refused for good is given. */
    @PluginMethod
    public void openSettings(PluginCall call) {
        Uri chalker = Uri.fromParts("package", getContext().getPackageName(), null);
        getActivity().startActivity(new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, chalker));
        call.resolve();
    }

    @PluginMethod
    public void read(PluginCall call) {
        if (!connected()) {
            call.resolve(new JSObject().put("state", "off"));
            return;
        }
        try {
            call.resolve(allowed() ? events(getContext().getContentResolver()) : new JSObject().put("state", "refused"));
        } catch (SecurityException error) { // taken back meanwhile
            call.resolve(new JSObject().put("state", "refused"));
        } catch (RuntimeException error) {
            call.reject("The calendar could not be read", error);
        }
    }

    private static JSObject events(ContentResolver phone) {
        String calendar = null;
        try (
            Cursor found = query(
                phone.query(
                    Calendars.CONTENT_URI,
                    new String[] { Calendars._ID },
                    Calendars.ACCOUNT_NAME + " = ? and " + Calendars.ACCOUNT_TYPE + " = ?",
                    new String[] { "Peppy", "LOCAL" },
                    Calendars._ID
                )
            )
        ) {
            if (found.moveToFirst()) calendar = found.getString(0);
        }
        if (calendar == null) return new JSObject().put("state", "missing");

        ZoneId here = ZoneId.systemDefault();
        // A day more, for a class in another time zone: the page takes those from today on.
        long from = LocalDate.now(here).minusDays(1).atStartOfDay(here).toInstant().toEpochMilli();
        JSArray events = new JSArray();
        try (
            Cursor found = query(
                phone.query(
                    Events.CONTENT_URI,
                    new String[] { Events._ID, Events.TITLE, Events.DTSTART, Events.DTEND, Events.EVENT_TIMEZONE },
                    Events.CALENDAR_ID + " = ? and " + Events.DELETED + " = 0 and " + Events.DTSTART + " >= ?",
                    new String[] { calendar, String.valueOf(from) },
                    Events.DTSTART
                )
            )
        ) {
            while (found.moveToNext()) {
                String name = found.getString(1);
                if (name == null || name.isBlank()) continue;
                long start = found.getLong(2);
                BookedTimes times = BookedTimes.of(start, found.isNull(3) ? start : found.getLong(3), found.getString(4), here);
                events.put(
                    new JSObject()
                        .put("id", String.valueOf(found.getLong(0)))
                        .put("name", name.trim())
                        .put("day", times.day)
                        .put("startsAt", times.startsAt)
                        .put("endsAt", times.endsAt)
                );
            }
        }
        return new JSObject().put("state", "read").put("events", events);
    }

    /** Android gives no answer at all when its calendar fails: that is not an empty calendar. */
    private static Cursor query(Cursor answer) {
        if (answer == null) throw new IllegalStateException("No answer from the calendar");
        return answer;
    }
}

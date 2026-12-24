package eu.hoareaumarion.chalker;

import android.annotation.SuppressLint;
import android.app.AlarmManager;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.net.Uri;
import androidx.core.app.NotificationCompat;
import androidx.core.app.NotificationManagerCompat;
import java.time.ZoneId;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Random;
import java.util.Set;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/**
 * Makes the phone match the list of reminders the page gave (app/src/reminders): shows what is due, takes away what was
 * shown of a plan that has gone, and sets the alarm for the next one. The alarms, a boot, an update and a change of the
 * clock all come here, without the page. Every method holds the same lock: two alarms of one reminder, or one that fires
 * while the list is replaced, show it once.
 *
 * Only the next reminder has alarms, two for the same instant: Android holds a window of ten minutes while it dozes, and
 * may delay the other one by an hour. No exact alarm, which needs a permission (issue #1123).
 */
final class ReminderCenter {

    static final String CHANNEL = "reminders";
    static final String OPEN = "eu.hoareaumarion.chalker.OPEN";
    static final String ADDRESS = "address";
    private static final long WINDOW = 10 * 60 * 1000;
    private static final int NOTIFICATION = 1;
    private static final Object LOCK = new Object();
    private static final Random RANDOM = new Random();

    private ReminderCenter() {}

    private static SharedPreferences kept(Context context) {
        return context.getSharedPreferences("reminders", Context.MODE_PRIVATE);
    }

    static boolean enabled(Context context) {
        return kept(context).getBoolean("enabled", false);
    }

    static boolean asked(Context context) {
        return kept(context).getBoolean("asked", false);
    }

    static void markAsked(Context context) {
        kept(context).edit().putBoolean("asked", true).apply();
    }

    static void setEnabled(Context context, boolean enabled) {
        synchronized (LOCK) {
            kept(context).edit().putBoolean("enabled", enabled).apply();
            refresh(context);
        }
    }

    /** The list and the words of the page, which replace those of before. */
    static void replace(Context context, String list) {
        synchronized (LOCK) {
            kept(context).edit().putString("list", list).apply();
            refresh(context);
        }
    }

    /** The channel of the reminders, under the name the page gave; the run has its own (#1122). */
    static void channel(Context context, String name) {
        context
            .getSystemService(NotificationManager.class)
            .createNotificationChannel(new NotificationChannel(CHANNEL, name, NotificationManager.IMPORTANCE_DEFAULT));
    }

    /** Whether Android lets the reminders through. */
    static boolean allowed(Context context) {
        if (!NotificationManagerCompat.from(context).areNotificationsEnabled()) return false;
        NotificationChannel channel = context.getSystemService(NotificationManager.class).getNotificationChannel(CHANNEL);
        return channel == null || channel.getImportance() != NotificationManager.IMPORTANCE_NONE;
    }

    static void refresh(Context context) {
        synchronized (LOCK) {
            SharedPreferences kept = kept(context);
            NotificationManagerCompat notifications = NotificationManagerCompat.from(context);
            try {
                JSONObject list = new JSONObject(kept.getString("list", "{}"));
                List<ReminderSchedule.Reminder> reminders = new ArrayList<>();
                List<JSONObject> words = new ArrayList<>();
                Set<String> keys = new HashSet<>();
                JSONArray given = list.optJSONArray("reminders");
                for (int i = 0; given != null && i < given.length(); i++) {
                    JSONObject one = given.getJSONObject(i);
                    reminders.add(
                        new ReminderSchedule.Reminder(
                            one.getString("key"),
                            one.getString("session"),
                            one.getString("date"),
                            one.getString("time"),
                            one.getLong("from"),
                            one.getLong("until")
                        )
                    );
                    words.add(one);
                    keys.add(one.getString("key"));
                }

                // A plan moved, done or deleted has other keys, or none: what was shown of it goes.
                Set<String> shown = new HashSet<>();
                for (String key : kept.getStringSet("shown", Set.of())) {
                    if (keys.contains(key)) shown.add(key);
                    else notifications.cancel(key, NOTIFICATION);
                }

                Long next = null;
                if (!enabled(context)) {
                    for (String key : shown) notifications.cancel(key, NOTIFICATION);
                } else {
                    String held = list.isNull("held") ? null : list.optString("held");
                    ReminderSchedule.Plan plan = ReminderSchedule.plan(
                        reminders,
                        shown,
                        held,
                        System.currentTimeMillis(),
                        ZoneId.systemDefault()
                    );
                    next = plan.next;
                    // Refused, it is not marked: given back in Android's settings, it is shown if still due.
                    if (!plan.due.isEmpty() && allowed(context)) {
                        channel(context, list.getString("channel"));
                        for (ReminderSchedule.Reminder due : plan.due) {
                            JSONObject one = words.get(reminders.indexOf(due));
                            JSONArray bodies = list.getJSONObject("bodies").getJSONArray(one.getString("kind"));
                            shown.add(due.key);
                            show(
                                context,
                                due.key,
                                one.getString("title"),
                                bodies.getString(RANDOM.nextInt(bodies.length())),
                                one.getString("address")
                            );
                        }
                    }
                }
                kept.edit().putStringSet("shown", shown).apply();
                arm(context, next);
            } catch (JSONException error) {
                throw new IllegalStateException("The list of the reminders cannot be read", error);
            }
        }
    }

    /** A notification whose tap opens a page of the app: that of a reminder, and of the test. */
    @SuppressLint("MissingPermission") // asked before: `allowed` is false without it
    static void show(Context context, String tag, String title, String body, String address) {
        Intent open = new Intent(context, MainActivity.class)
            .setAction(OPEN)
            .setData(Uri.fromParts("chalker-reminder", tag, null)) // one intent of its own for each
            .putExtra(ADDRESS, address)
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_SINGLE_TOP);
        NotificationManagerCompat.from(context).notify(
            tag,
            NOTIFICATION,
            new NotificationCompat.Builder(context, CHANNEL)
                .setSmallIcon(R.drawable.ic_notification)
                .setContentTitle(title)
                .setContentText(body)
                .setStyle(new NotificationCompat.BigTextStyle().bigText(body))
                .setCategory(NotificationCompat.CATEGORY_REMINDER)
                .setContentIntent(PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT))
                .setAutoCancel(true)
                .build()
        );
    }

    private static void arm(Context context, Long at) {
        AlarmManager alarms = context.getSystemService(AlarmManager.class);
        PendingIntent windowed = alarm(context, "window");
        PendingIntent dozing = alarm(context, "idle");
        if (at == null) {
            alarms.cancel(windowed);
            alarms.cancel(dozing);
        } else {
            alarms.setWindow(AlarmManager.RTC_WAKEUP, at, WINDOW, windowed);
            alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, at, dozing);
        }
    }

    private static PendingIntent alarm(Context context, String which) {
        return PendingIntent.getBroadcast(
            context,
            0,
            new Intent(context, ReminderReceiver.class).setAction("eu.hoareaumarion.chalker.REMIND." + which),
            PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT
        );
    }
}

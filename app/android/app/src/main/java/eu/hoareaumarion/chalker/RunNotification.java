package eu.hoareaumarion.chalker;

import android.annotation.SuppressLint;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.media.AudioAttributes;
import android.media.AudioFocusRequest;
import android.media.AudioManager;
import android.media.MediaPlayer;
import android.net.Uri;
import android.os.Build;
import android.os.SystemClock;
import android.os.VibrationEffect;
import android.os.Vibrator;
import androidx.core.app.NotificationCompat;
import androidx.core.app.NotificationManagerCompat;
import java.util.List;

/**
 * How a card of a run is drawn, and how the phone rings. Two channels, which the athlete sets in Android: the run, silent,
 * and the end of a timer, with its sound. Those of the reminders are apart.
 */
final class RunNotification {

    /** Those of the reminders have a tag. */
    static final int CARD = 11;
    private static final int END = 12;
    private static final int END_GROUP = 13;

    private static final String RUN_CHANNEL = "run";
    private static final String END_CHANNEL = "run-end";
    private static final long[] VIBRATION = { 0, 200, 100, 200 };
    private static final AudioAttributes SOUND = new AudioAttributes.Builder()
        .setUsage(AudioAttributes.USAGE_NOTIFICATION_EVENT)
        .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION)
        .build();

    private RunNotification() {}

    static void channels(Context context, RunCards cards) {
        NotificationChannel run = new NotificationChannel(RUN_CHANNEL, cards.runChannel, NotificationManager.IMPORTANCE_DEFAULT);
        run.setSound(null, null);
        run.setShowBadge(false);
        NotificationChannel end = new NotificationChannel(END_CHANNEL, cards.endChannel, NotificationManager.IMPORTANCE_HIGH);
        // By its name: Android keeps the address, and the number of a resource changes with a version.
        end.setSound(
            Uri.parse(ContentResolver.SCHEME_ANDROID_RESOURCE + "://" + context.getPackageName() + "/raw/timer_end"),
            SOUND
        );
        end.enableVibration(true);
        end.setVibrationPattern(VIBRATION);
        end.setShowBadge(false);
        context.getSystemService(NotificationManager.class).createNotificationChannels(List.of(run, end));
    }

    /** Whether Android shows the notification of a run. */
    static boolean allowed(Context context) {
        if (!NotificationManagerCompat.from(context).areNotificationsEnabled()) return false;
        NotificationChannel channel = context.getSystemService(NotificationManager.class).getNotificationChannel(RUN_CHANNEL);
        return channel == null || channel.getImportance() != NotificationManager.IMPORTANCE_NONE;
    }

    /** What a button does: `PAGE` answers it; without a page, `APP` opens and does what it says; `LATE` only opens it. */
    enum Buttons {
        PAGE,
        /** The app was swiped away. */
        APP,
        /** The page was told, and does not answer: opened, it does what was pressed. */
        LATE,
    }

    static Notification card(Context context, RunCards cards, RunCards.Card card, long now, Buttons buttons) {
        NotificationCompat.Builder drawn = new NotificationCompat.Builder(context, RUN_CHANNEL)
            .setSmallIcon(R.drawable.ic_notification)
            .setContentTitle(card.title)
            .setContentText(buttons == Buttons.LATE ? cards.late : card.text)
            .setOngoing(card.isOngoing)
            .setRequestPromotedOngoing(card.isOngoing)
            .setOnlyAlertOnce(true)
            .setSilent(true)
            .setCategory(NotificationCompat.CATEGORY_STOPWATCH)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
            .setForegroundServiceBehavior(NotificationCompat.FOREGROUND_SERVICE_IMMEDIATE)
            .setContentIntent(open(context))
            .setDeleteIntent(RunService.dismissed(context));
        if (card.chip != null) drawn.setShortCriticalText(card.chip);
        // Android draws the time by itself, from an instant of the clock on the wall.
        if (card.hasClock) {
            drawn
                .setWhen(System.currentTimeMillis() + (card.countsUp ? card.from : card.to) - now)
                .setShowWhen(true)
                .setUsesChronometer(true)
                .setChronometerCountDown(!card.countsUp);
        } else {
            drawn.setShowWhen(false);
        }
        if (card.hasBar) {
            int done = (int) ((1000 * card.doneAt(now)) / Math.max(1, card.total));
            if (Build.VERSION.SDK_INT >= 36) {
                drawn.setStyle(
                    new NotificationCompat.ProgressStyle()
                        .addProgressSegment(new NotificationCompat.ProgressStyle.Segment(1000))
                        .setProgress(done)
                );
            } else {
                drawn.setProgress(1000, done, false);
            }
        }
        for (RunCards.Button button : card.buttons) {
            if (buttons == Buttons.LATE) {
                drawn.addAction(0, button.text, open(context));
                continue;
            }
            boolean hasPage = buttons == Buttons.PAGE;
            Intent pressed = pressed(context, hasPage ? RunService.class : MainActivity.class, cards.run, card.key, button.press);
            if (!hasPage) pressed.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_SINGLE_TOP);
            int flags = PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT;
            drawn.addAction(
                0,
                button.text,
                hasPage ? PendingIntent.getService(context, 0, pressed, flags) : PendingIntent.getActivity(context, 0, pressed, flags)
            );
        }
        return drawn.build();
    }

    private static Intent pressed(Context context, Class<?> to, String run, String key, String press) {
        return new Intent(context, to)
            .setAction(RunTimer.PRESS)
            .setData(Uri.fromParts("chalker-run", run + "/" + key + "/" + press, null)) // one intent of its own for each
            .putExtra("run", run)
            .putExtra("key", key)
            .putExtra("press", press);
    }

    private static PendingIntent open(Context context) {
        Intent open = new Intent(context, MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_SINGLE_TOP);
        return PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_IMMUTABLE);
    }

    /**
     * Rings once, by one source. The end of a timer is a notification: its channel sounds, or not, as the athlete set it.
     * The app sounds by itself for a beep alone, as some phones lower the notifications that follow one another, and when
     * Android shows none of its notifications; never when the athlete silenced the channel.
     */
    @SuppressLint("MissingPermission") // without it, Android shows none: `areNotificationsEnabled`
    static void ring(Context context, RunCards.Ring ring) {
        NotificationManagerCompat notifications = NotificationManagerCompat.from(context);
        if (ring.title == null || !notifications.areNotificationsEnabled()) {
            sound(context);
            return;
        }
        // A whole group, though of one: Android groups by itself the notifications that have none, this one with the card of
        // the run, and leaves an empty one behind when this one goes away.
        NotificationCompat.Builder drawn = new NotificationCompat.Builder(context, END_CHANNEL)
            .setSmallIcon(R.drawable.ic_notification)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
            .setContentIntent(open(context))
            .setAutoCancel(true)
            .setTimeoutAfter(60_000)
            .setGroup(END_CHANNEL)
            .setGroupAlertBehavior(NotificationCompat.GROUP_ALERT_CHILDREN);
        notifications.notify(END_GROUP, drawn.setGroupSummary(true).build());
        notifications.notify(END, drawn.setGroupSummary(false).setContentTitle(ring.title).setContentText(ring.text).build());
    }

    static void clearEnd(Context context) {
        NotificationManagerCompat notifications = NotificationManagerCompat.from(context);
        notifications.cancel(END);
        notifications.cancel(END_GROUP);
    }

    /** The beep and the vibration of the channel, as far as the channel and the phone allow them. */
    private static void sound(Context context) {
        NotificationManager notifications = context.getSystemService(NotificationManager.class);
        NotificationChannel channel = notifications.getNotificationChannel(END_CHANNEL);
        if (channel == null || channel.getImportance() < NotificationManager.IMPORTANCE_DEFAULT) return;
        if (notifications.getCurrentInterruptionFilter() > NotificationManager.INTERRUPTION_FILTER_ALL) return;
        AudioManager audio = context.getSystemService(AudioManager.class);
        int mode = audio.getRingerMode();
        if (mode == AudioManager.RINGER_MODE_SILENT) return;
        if (channel.shouldVibrate()) vibrate(context);
        if (mode == AudioManager.RINGER_MODE_NORMAL && channel.getSound() != null) beep(context, audio);
    }

    @SuppressWarnings("deprecation") // what replaces it exists from Android 13 only
    private static void vibrate(Context context) {
        Vibrator vibrator = context.getSystemService(Vibrator.class);
        if (vibrator != null) vibrator.vibrate(VibrationEffect.createWaveform(VIBRATION, -1), SOUND);
    }

    /** The music goes lower for the time of the beep. */
    private static void beep(Context context, AudioManager audio) {
        MediaPlayer player = MediaPlayer.create(context, R.raw.timer_end, SOUND, audio.generateAudioSessionId());
        if (player == null) return;
        AudioFocusRequest focus = new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN_TRANSIENT_MAY_DUCK)
            .setAudioAttributes(SOUND)
            .build();
        audio.requestAudioFocus(focus);
        player.setOnCompletionListener(done -> {
            audio.abandonAudioFocusRequest(focus);
            done.release();
        });
        player.setOnErrorListener((failed, what, extra) -> {
            audio.abandonAudioFocusRequest(focus);
            failed.release();
            return true;
        });
        player.start();
    }

    /** Now, on the clock of the cards. */
    static long now() {
        return SystemClock.elapsedRealtime();
    }
}

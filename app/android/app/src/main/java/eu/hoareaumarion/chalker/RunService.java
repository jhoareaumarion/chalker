package eu.hoareaumarion.chalker;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.os.Build;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import androidx.core.app.ServiceCompat;

/**
 * Keeps a run going with the phone locked or the app in the background: shows its cards and rings, each at its instant. It
 * decides nothing: the page gives the cards (RunCards.java) and gets the buttons. It lives from the first step until the
 * session is saved or left, and Android does not start it again by itself: the app then says that it was stopped.
 *
 * Everything here runs on the main thread.
 */
public class RunService extends Service {

    private static final String START = "start";
    private static final String DISMISSED = "dismissed";
    /** The page may find that a timer ended just before this service does. */
    private static final long AHEAD = 50;
    /** What the phone stays awake for after the last ring: its sound. */
    private static final long MARGIN = 5_000;

    private static RunService running;
    /** Given to a service that Android is starting. */
    private static RunCards starting;
    /** The run was left before its service began: Android still waits for its notification. */
    private static boolean isLeft;
    private static RunTimer page;
    private static boolean visible;

    private final Handler handler = new Handler(Looper.getMainLooper());
    private final Runnable step = this::step;
    private PowerManager.WakeLock awake;
    private RunCards cards;
    private RunCards.Card drawn;
    /** The athlete swiped the notification away: it comes back when they go on with the session in the app. */
    private boolean isDismissed;

    /** @throws IllegalStateException when Android does not let the service start. */
    static void show(Context context, RunCards cards, boolean again) {
        if (running != null) {
            running.play(cards, again);
            return;
        }
        boolean isStarting = starting != null;
        starting = cards;
        isLeft = false;
        if (isStarting) return;
        try {
            context.startForegroundService(new Intent(context, RunService.class).setAction(START));
        } catch (RuntimeException error) {
            starting = null;
            throw error;
        }
    }

    static void leave(Context context) {
        isLeft = true;
        if (running != null) running.end();
        else RunNotification.clearEnd(context);
    }

    /** The session it goes on with; null without one. */
    static String current() {
        if (running != null && running.cards != null) return running.cards.run;
        return starting == null || isLeft ? null : starting.run;
    }

    /** The page that answers the buttons; null once it is gone. */
    static void setPage(RunTimer answers) {
        page = answers;
        if (running != null && running.cards != null) running.draw(true);
    }

    static RunTimer page() {
        return page;
    }

    /** On screen, the page sounds and shows by itself. */
    static void setVisible(Context context, boolean isVisible) {
        visible = isVisible;
        if (isVisible) RunNotification.clearEnd(context);
    }

    static PendingIntent dismissed(Context context) {
        Intent intent = new Intent(context, RunService.class).setAction(DISMISSED);
        return PendingIntent.getService(context, 0, intent, PendingIntent.FLAG_IMMUTABLE);
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        String action = intent == null ? null : intent.getAction();
        if (START.equals(action)) {
            begin();
        } else if (cards == null) {
            // A button that outlived its run.
            stopSelf();
        } else if (DISMISSED.equals(action)) {
            isDismissed = true;
        } else if (RunTimer.PRESS.equals(action)) {
            RunNotification.clearEnd(this);
            if (page != null) page.pressed(intent);
        }
        return START_NOT_STICKY;
    }

    private void begin() {
        RunCards given = starting;
        starting = null;
        if (given == null) {
            if (cards == null) stopSelf();
            return;
        }
        running = this;
        cards = given;
        RunNotification.channels(this, given);
        long now = RunNotification.now();
        drawn = given.cardAt(now);
        foreground(RunNotification.card(this, given, drawn, now, page != null));
        if (isLeft) end();
        else play(given, true);
    }

    private void foreground(Notification notification) {
        int type = Build.VERSION.SDK_INT >= 34 ? ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE : 0;
        ServiceCompat.startForeground(this, RunNotification.CARD, notification, type);
    }

    private void play(RunCards next, boolean again) {
        if (cards != next) ring(cards, RunNotification.now() + AHEAD);
        cards = next;
        if (again) isDismissed = false;
        drawn = null;
        stayAwake();
        step();
    }

    /** Rings and shows what is due, then sleeps until the next change. */
    private void step() {
        handler.removeCallbacks(step);
        long now = RunNotification.now();
        ring(cards, now);
        draw(false);
        Long next = cards.nextAt(now);
        long wait = next == null ? Long.MAX_VALUE : Math.max(1, next - now);
        // The bar, a hundredth at a time.
        if (drawn.hasBar && drawn.moves) wait = Math.min(wait, Math.max(1_000, drawn.total / 100));
        if (wait != Long.MAX_VALUE) handler.postDelayed(step, wait);
    }

    private void ring(RunCards list, long until) {
        for (RunCards.Ring ring : list.due(until)) if (!visible) RunNotification.ring(this, ring);
    }

    private void draw(boolean isForced) {
        long now = RunNotification.now();
        RunCards.Card card = cards.cardAt(now);
        boolean isMoving = card.hasBar && card.moves && getSystemService(PowerManager.class).isInteractive();
        if (isDismissed || (card == drawn && !isMoving && !isForced)) {
            drawn = card;
            return;
        }
        drawn = card;
        getSystemService(NotificationManager.class).notify(
            RunNotification.CARD,
            RunNotification.card(this, cards, card, now, page != null)
        );
    }

    /** Until the last card or ring, and never longer: a list has an end, and a pause has none to wait for. */
    private void stayAwake() {
        long now = RunNotification.now();
        Long last = cards.lastAt(now);
        sleep();
        if (last == null) return;
        awake = getSystemService(PowerManager.class).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "chalker:run");
        awake.setReferenceCounted(false);
        awake.acquire(last - now + MARGIN);
    }

    private void sleep() {
        if (awake == null) return;
        if (awake.isHeld()) awake.release();
        awake = null;
    }

    private void end() {
        handler.removeCallbacks(step);
        sleep();
        cards = null;
        if (running == this) running = null;
        RunNotification.clearEnd(this);
        ServiceCompat.stopForeground(this, ServiceCompat.STOP_FOREGROUND_REMOVE);
        stopSelf();
    }

    /** Swiped away from the recent apps: the page goes with it, and the run goes on to what waits for the athlete. */
    @Override
    public void onTaskRemoved(Intent root) {
        visible = false;
        setPage(null);
    }

    @Override
    public void onDestroy() {
        handler.removeCallbacks(step);
        sleep();
        if (running == this) running = null;
        cards = null;
    }
}

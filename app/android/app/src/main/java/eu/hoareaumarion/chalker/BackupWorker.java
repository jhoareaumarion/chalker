package eu.hoareaumarion.chalker;

import android.content.Context;
import androidx.annotation.NonNull;
import androidx.work.BackoffPolicy;
import androidx.work.Constraints;
import androidx.work.Data;
import androidx.work.ExistingPeriodicWorkPolicy;
import androidx.work.ExistingWorkPolicy;
import androidx.work.NetworkType;
import androidx.work.OneTimeWorkRequest;
import androidx.work.PeriodicWorkRequest;
import androidx.work.WorkInfo;
import androidx.work.WorkManager;
import androidx.work.Worker;
import androidx.work.WorkerParameters;
import java.time.LocalTime;
import java.time.ZonedDateTime;
import java.util.Random;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.TimeUnit;

/**
 * When {@link Backups} runs, the app closed or not: docs/reference/backups-of-the-app.md. Android keeps what is planned
 * here over a restart of the phone and an update of the app, and decides of the moment.
 */
public final class BackupWorker extends Worker {

    private static final String NIGHT = "backup-night";
    private static final String SOON = "backup-soon";
    private static final String NOW = "backup-now";
    private static final String ASKED = "asked";
    private static final LocalTime HOUR = LocalTime.of(3, 0);
    /** After these, the night takes over: about 8 hours. */
    private static final int TRIES = 4;

    public BackupWorker(@NonNull Context context, @NonNull WorkerParameters parameters) {
        super(context, parameters);
    }

    /**
     * Every night from now on, on any network. Planned again each time, so that neither a delay nor a clock that moves
     * shifts it. Not on the main thread.
     */
    static void everyNight(Context context) {
        if (isTooFar(context)) WorkManager.getInstance(context).cancelUniqueWork(NIGHT);
        ZonedDateTime next = nextNight(ZonedDateTime.now()).plusSeconds(new Random().nextInt(3600)); // not all phones at once
        WorkManager.getInstance(context).enqueueUniquePeriodicWork(
            NIGHT,
            ExistingPeriodicWorkPolicy.UPDATE,
            new PeriodicWorkRequest.Builder(BackupWorker.class, 1, TimeUnit.DAYS)
                .addTag(NIGHT)
                .setConstraints(onNetwork())
                .setNextScheduleTimeOverride(next.toInstant().toEpochMilli())
                .build()
        );
    }

    /**
     * Planned while the clock was ahead, by a month for instance. An update would keep it there: WorkManager never plans
     * before the last time that it planned.
     */
    private static boolean isTooFar(Context context) {
        long tomorrow = System.currentTimeMillis() + TimeUnit.HOURS.toMillis(26);
        try {
            for (WorkInfo one : WorkManager.getInstance(context).getWorkInfosForUniqueWork(NIGHT).get()) {
                // One that is over has no next time: Long.MAX_VALUE.
                if (!one.getState().isFinished() && one.getState() != WorkInfo.State.RUNNING && one.getNextScheduleTimeMillis() > tomorrow) return true;
            }
        } catch (ExecutionException | InterruptedException unknown) {
            // planned as usual
        }
        return false;
    }

    static ZonedDateTime nextNight(ZonedDateTime now) {
        ZonedDateTime tonight = now.with(HOUR);
        return tonight.isAfter(now) ? tonight : now.plusDays(1).with(HOUR);
    }

    /** As soon as there is a network, then further and further apart. */
    static void soon(Context context) {
        WorkManager.getInstance(context).enqueueUniqueWork(
            SOON,
            ExistingWorkPolicy.KEEP,
            new OneTimeWorkRequest.Builder(BackupWorker.class)
                .addTag(SOON)
                .setConstraints(onNetwork())
                .setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 30, TimeUnit.MINUTES)
                .build()
        );
    }

    /** The athlete waits for it: without a network, it says so at once. */
    static void now(Context context) {
        WorkManager.getInstance(context).enqueueUniqueWork(
            NOW,
            ExistingWorkPolicy.KEEP,
            new OneTimeWorkRequest.Builder(BackupWorker.class)
                .setInputData(new Data.Builder().putLong(ASKED, System.currentTimeMillis()).build())
                .build()
        );
    }

    /** No more, and what is running stops. */
    static void never(Context context) {
        WorkManager works = WorkManager.getInstance(context);
        for (String one : new String[] { NIGHT, SOON, NOW }) works.cancelUniqueWork(one);
    }

    private static Constraints onNetwork() {
        return new Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build();
    }

    @NonNull
    @Override
    public Result doWork() {
        Context context = getApplicationContext();
        Backups backups = BackupPhone.backups(context);
        long asked = getInputData().getLong(ASKED, 0);
        boolean again = backups.run(asked, this::isStopped);
        if (!backups.isOn() || isStopped()) return Result.success(); // Android plans again what it stopped itself
        if (getTags().contains(NIGHT)) everyNight(context);
        if (!again) return Result.success();
        if (getTags().contains(SOON)) return getRunAttemptCount() < TRIES ? Result.retry() : Result.success();
        soon(context);
        return Result.success();
    }
}

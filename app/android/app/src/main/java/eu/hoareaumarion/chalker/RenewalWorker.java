package eu.hoareaumarion.chalker;

import android.content.Context;
import androidx.annotation.NonNull;
import androidx.work.BackoffPolicy;
import androidx.work.Constraints;
import androidx.work.ExistingWorkPolicy;
import androidx.work.NetworkType;
import androidx.work.OneTimeWorkRequest;
import androidx.work.WorkManager;
import androidx.work.Worker;
import androidx.work.WorkerParameters;
import java.util.concurrent.TimeUnit;

/**
 * Renews the access of Withings once there is a network, after a renewal that got no good answer: if only the answer was
 * lost, the former renewal token works for 8 hours more (ADR 0069), and the app may not be opened before.
 */
public final class RenewalWorker extends Worker {

    private static final String NAME = "withings-renewal";
    /** With 10 minutes, then twice as long each time, the last one is about 10 hours later. */
    private static final int TRIES = 6;

    public RenewalWorker(@NonNull Context context, @NonNull WorkerParameters parameters) {
        super(context, parameters);
    }

    static void soon(Context context) {
        WorkManager.getInstance(context).enqueueUniqueWork(
            NAME,
            ExistingWorkPolicy.KEEP,
            new OneTimeWorkRequest.Builder(RenewalWorker.class)
                .setConstraints(new Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
                .setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 10, TimeUnit.MINUTES)
                .setInitialDelay(1, TimeUnit.MINUTES)
                .build()
        );
    }

    @NonNull
    @Override
    public Result doWork() {
        boolean again = Connections.access(getApplicationContext()).renewIfDue();
        return again && getRunAttemptCount() < TRIES ? Result.retry() : Result.success();
    }
}

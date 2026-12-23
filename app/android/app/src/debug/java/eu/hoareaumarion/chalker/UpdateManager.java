package eu.hoareaumarion.chalker;

import android.app.Activity;
import android.os.Handler;
import android.os.Looper;
import com.google.android.play.core.appupdate.AppUpdateManager;
import com.google.android.play.core.appupdate.AppUpdateManagerFactory;
import com.google.android.play.core.appupdate.testing.FakeAppUpdateManager;
import com.google.android.play.core.install.model.AppUpdateType;
import com.google.android.play.core.install.model.InstallErrorCode;

/**
 * Google Play, or Google's stand-in, to see the offer of an update without a version in the store
 * (docs/how-to/publish-the-android-app.md):
 *
 *   adb shell am start -n eu.hoareaumarion.chalker.test/eu.hoareaumarion.chalker.MainActivity --es update works
 *
 * « works », or « network » and « full » for a download that fails.
 */
final class UpdateManager {

    private static final long STEP = 4_000_000;
    private static final long TOTAL = 7 * STEP;

    static AppUpdateManager create(Activity activity) {
        String update = activity.getIntent().getStringExtra("update");
        if (update == null) return AppUpdateManagerFactory.create(activity);

        FakeAppUpdateManager play = new FakeAppUpdateManager(activity);
        play.setUpdateAvailable(Integer.MAX_VALUE, AppUpdateType.FLEXIBLE);
        play.setUpdatePriority(5);
        Handler handler = new Handler(Looper.getMainLooper());
        handler.post(
            new Runnable() {
                private long done = -1;

                @Override
                public void run() {
                    // The stand-in has no window: the athlete accepts.
                    if (play.isConfirmationDialogVisible()) {
                        play.userAcceptsUpdate();
                        play.setInstallErrorCode(InstallErrorCode.NO_ERROR);
                        play.setTotalBytesToDownload(TOTAL);
                        play.downloadStarts();
                        done = 0;
                    } else if (done >= 0) {
                        done += STEP;
                        play.setBytesDownloaded(done);
                        if (done == TOTAL) {
                            play.downloadCompletes();
                            done = -1;
                        } else if (done > TOTAL / 2 && !update.equals("works")) {
                            play.setInstallErrorCode(
                                update.equals("full") ? InstallErrorCode.ERROR_INSTALL_NOT_ALLOWED : InstallErrorCode.ERROR_UNKNOWN
                            );
                            play.downloadFails();
                            done = -1;
                        }
                    } else if (play.isInstallSplashScreenVisible()) {
                        play.installCompletes();
                    }
                    if (!activity.isDestroyed()) handler.postDelayed(this, 700);
                }
            }
        );
        return play;
    }
}

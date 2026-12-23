package eu.hoareaumarion.chalker;

import android.app.Activity;
import com.google.android.play.core.appupdate.AppUpdateManager;
import com.google.android.play.core.appupdate.AppUpdateManagerFactory;

/** Google Play. « Chalker test » can have a stand-in: src/debug. */
final class UpdateManager {

    static AppUpdateManager create(Activity activity) {
        return AppUpdateManagerFactory.create(activity);
    }
}

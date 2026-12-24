package eu.hoareaumarion.chalker;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

/**
 * An alarm of the reminders, and what takes the alarms away or moves their instants: a restart of the phone, an update
 * of the app, a change of the clock or of the time zone. Each time, the list is looked at again.
 */
public class ReminderReceiver extends BroadcastReceiver {

    @Override
    public void onReceive(Context context, Intent intent) {
        ReminderCenter.refresh(context);
    }
}

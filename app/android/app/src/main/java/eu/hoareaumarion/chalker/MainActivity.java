package eu.hoareaumarion.chalker;

import android.os.Bundle;
import androidx.activity.EdgeToEdge;
import com.getcapacitor.BridgeActivity;

public class MainActivity extends BridgeActivity {

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        registerPlugin(PlayUpdate.class);
        registerPlugin(Backup.class);
        registerPlugin(DatabaseFile.class);
        registerPlugin(LogbookFiles.class);
        registerPlugin(Account.class);
        registerPlugin(Connections.class);
        registerPlugin(PeppyCalendar.class);
        registerPlugin(Reminders.class);
        registerPlugin(ScreenOn.class);
        registerPlugin(MusicLower.class);
        registerPlugin(RunTimer.class);
        super.onCreate(savedInstanceState);
        EdgeToEdge.enable(this);
    }
}

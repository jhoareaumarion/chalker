package eu.hoareaumarion.chalker;

import android.content.Context;
import android.util.AttributeSet;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputConnection;
import androidx.core.view.inputmethod.EditorInfoCompat;
import com.getcapacitor.CapacitorWebView;

/** The page of the app (capacitor_bridge_layout_main.xml), which can ask the keyboard to forget what is typed. */
public class ChalkerWebView extends CapacitorWebView {

    /** While a recovery key is typed. A web page has no way of asking for it. */
    static volatile boolean typesSecrets;

    public ChalkerWebView(Context context, AttributeSet attributes) {
        super(context, attributes);
    }

    @Override
    public InputConnection onCreateInputConnection(EditorInfo field) {
        InputConnection connection = super.onCreateInputConnection(field);
        if (typesSecrets) field.imeOptions |= EditorInfoCompat.IME_FLAG_NO_PERSONALIZED_LEARNING;
        return connection;
    }
}

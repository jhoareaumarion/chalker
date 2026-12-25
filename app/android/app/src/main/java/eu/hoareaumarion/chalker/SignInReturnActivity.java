package eu.hoareaumarion.chalker;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;

/**
 * Receives the return address of a sign-in page, that of Chalker or of a brand, from a browser that has no Auth Tab, and
 * brings Chalker back over that page. Any application can start it: Homelab.finish and BrandAccess.finish check what it
 * brings, each its own. The address is not given to MainActivity as
 * the address of its intent, which Capacitor shows to the page.
 */
public class SignInReturnActivity extends Activity {

    /** For Account. */
    static final String ADDRESS = "eu.hoareaumarion.chalker.SIGN_IN_RETURN";
    /** For Connections. */
    static final String CONNECTED = "eu.hoareaumarion.chalker.CONNECTED";

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        Intent app = new Intent(this, MainActivity.class).addFlags(
            Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP | Intent.FLAG_ACTIVITY_SINGLE_TOP
        );
        String address = getIntent().getDataString();
        startActivity(app.putExtra(BrandAccess.isReturn(getPackageName(), address) ? CONNECTED : ADDRESS, address));
        finish();
    }
}

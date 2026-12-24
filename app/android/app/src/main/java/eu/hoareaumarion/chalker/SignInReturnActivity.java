package eu.hoareaumarion.chalker;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;

/**
 * Receives the return address of the sign-in page from a browser that has no Auth Tab, and brings Chalker back over that
 * page. Any application can start it: Homelab.finish checks what it brings. The address is not given to MainActivity as
 * the address of its intent, which Capacitor shows to the page.
 */
public class SignInReturnActivity extends Activity {

    static final String ADDRESS = "eu.hoareaumarion.chalker.SIGN_IN_RETURN";

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        Intent app = new Intent(this, MainActivity.class).addFlags(
            Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP | Intent.FLAG_ACTIVITY_SINGLE_TOP
        );
        startActivity(app.putExtra(ADDRESS, getIntent().getDataString()));
        finish();
    }
}

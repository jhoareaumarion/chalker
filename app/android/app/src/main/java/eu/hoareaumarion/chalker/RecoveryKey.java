package eu.hoareaumarion.chalker;

import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.os.PersistableBundle;

/**
 * The recovery key on this phone (ADR 0067): in a file that Android never backs up, encrypted by a key of the Android
 * Keystore that asks for no unlocking, since a backup is made at night. Never in the log.
 */
final class RecoveryKey {

    private static final String NAME = "chalker-recovery-key";

    private RecoveryKey() {}

    /** Null when there is none, or when the Keystore lost what protects it. */
    static String read(Context context) {
        return new KeptSecret(context, NAME).read();
    }

    /** False when it could not be kept: a backup must not be made with a key that this phone does not have. */
    static boolean write(Context context, String key) {
        KeptSecret secret = new KeptSecret(context, NAME);
        return secret.write(key) && key.equals(secret.read());
    }

    /** False when the phone still has it. */
    static boolean forget(Context context) {
        return new KeptSecret(context, NAME).write(null);
    }

    /** As the athlete reads it: 7Q4M X2KD... */
    static String inGroups(String key) {
        return key.replaceAll("(.{4})(?=.)", "$1 ");
    }

    /**
     * For a password manager. It is marked as a secret: Android does not show it, and the keyboards that respect the mark
     * do not keep it. Whether another device receives it is for the keyboard or the maker: no application can forbid it.
     */
    static void copy(Context context, String key) {
        ClipData clip = ClipData.newPlainText("", inGroups(key));
        PersistableBundle secret = new PersistableBundle();
        secret.putBoolean("android.content.extra.IS_SENSITIVE", true); // the name before Android 13 is the same
        clip.getDescription().setExtras(secret);
        context.getSystemService(ClipboardManager.class).setPrimaryClip(clip);
    }
}

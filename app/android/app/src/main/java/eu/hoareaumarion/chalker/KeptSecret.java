package eu.hoareaumarion.chalker;

import android.content.Context;
import android.util.AtomicFile;
import com.google.crypto.tink.Aead;
import com.google.crypto.tink.integration.android.AndroidKeystore;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;

/**
 * A text in a file that Android never backs up, encrypted with AES-256-GCM by a key of the Android Keystore, which cannot
 * leave the phone. Some phones lose that key: the text is then gone, as if it had never been written.
 */
final class KeptSecret implements BrandAccess.Kept {

    private final AtomicFile file;
    private final String name;

    KeptSecret(Context context, String name) {
        this.name = name;
        file = new AtomicFile(new File(context.getNoBackupFilesDir(), name));
    }

    @Override
    public synchronized String read() {
        if (!file.getBaseFile().exists()) return null;
        try {
            return decrypted();
        } catch (IOException | GeneralSecurityException | RuntimeException first) {
            // The Keystore is a service of Android, which may have been busy: once more, then without it. The file stays:
            // the next opening may read it, and the next sign-in replaces it.
            try {
                return decrypted();
            } catch (IOException | GeneralSecurityException | RuntimeException lost) {
                return null;
            }
        }
    }

    private String decrypted() throws IOException, GeneralSecurityException {
        return new String(AndroidKeystore.getAead(name).decrypt(file.readFully(), purpose()), StandardCharsets.UTF_8);
    }

    @Override
    public synchronized boolean write(String text) {
        if (text == null) return forget();
        byte[] clear = text.getBytes(StandardCharsets.UTF_8);
        try {
            if (!AndroidKeystore.hasKey(name)) AndroidKeystore.generateNewAes256GcmKey(name);
            save(AndroidKeystore.getAead(name).encrypt(clear, purpose()));
            return true;
        } catch (IOException | GeneralSecurityException | RuntimeException lost) {
            // A key that no longer works: with a new one. Otherwise nothing is kept, rather than kept readable.
            forget();
            try {
                AndroidKeystore.generateNewAes256GcmKey(name);
                Aead key = AndroidKeystore.getAead(name);
                save(key.encrypt(clear, purpose()));
                return true;
            } catch (IOException | GeneralSecurityException | RuntimeException broken) {
                forget();
                return false;
            }
        }
    }

    @Override
    public synchronized boolean replace(String text) {
        try {
            if (AndroidKeystore.hasKey(name)) save(AndroidKeystore.getAead(name).encrypt(text.getBytes(StandardCharsets.UTF_8), purpose()));
        } catch (IOException | GeneralSecurityException | RuntimeException failure) {
            // what the file holds tells
        }
        return text.equals(read());
    }

    private void save(byte[] encrypted) throws IOException {
        FileOutputStream to = file.startWrite();
        try {
            to.write(encrypted);
            file.finishWrite(to);
        } catch (IOException failure) {
            file.failWrite(to);
            throw failure;
        }
    }

    /**
     * The key goes too: what the storage of the phone may still hold of the file cannot be read any more.
     *
     * @return whether nothing can be read any more: without its key, a file that stays says nothing
     */
    private boolean forget() {
        file.delete();
        try {
            AndroidKeystore.deleteKey(name);
        } catch (GeneralSecurityException | RuntimeException none) {
            // there was none, or it stays: what follows tells
        }
        if (!file.getBaseFile().exists()) return true;
        try {
            return !AndroidKeystore.hasKey(name);
        } catch (GeneralSecurityException | RuntimeException unknown) {
            return false;
        }
    }

    private byte[] purpose() {
        return name.getBytes(StandardCharsets.UTF_8);
    }
}

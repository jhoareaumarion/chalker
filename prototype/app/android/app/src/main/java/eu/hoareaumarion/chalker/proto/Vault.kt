package eu.hoareaumarion.chalker.proto

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.security.GeneralSecurityException
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/** Secrets sealed with AES-256-GCM by a key that never leaves the Android Keystore. The name of an entry is authenticated. */
class Vault(context: Context) : Store {
    private val prefs = context.getSharedPreferences("links", Context.MODE_PRIVATE)
    private val keys = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }

    private fun key(): SecretKey = keys.getKey(ALIAS, null) as SecretKey? ?: KeyGenerator.getInstance("AES", "AndroidKeyStore").apply {
        init(KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setKeySize(256).build())
    }.generateKey()

    override fun get(name: String): String? {
        val sealed = Base64.decode(prefs.getString(name, null) ?: return null, Base64.NO_WRAP)
        try {
            val cipher = Cipher.getInstance("AES/GCM/NoPadding")
            cipher.init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(128, sealed, 0, 12))
            cipher.updateAAD(name.toByteArray())
            return String(cipher.doFinal(sealed, 12, sealed.size - 12))
        } catch (_: GeneralSecurityException) {
            throw LinkError("Le stockage protégé ne s’ouvre plus. Appuie sur « Tout effacer » et recommence.")
        }
    }

    override fun put(name: String, value: String) {
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.ENCRYPT_MODE, key())
        cipher.updateAAD(name.toByteArray())
        check(prefs.edit().putString(name, Base64.encodeToString(cipher.iv + cipher.doFinal(value.toByteArray()), Base64.NO_WRAP)).commit())
    }

    override fun remove(name: String) { prefs.edit().remove(name).commit() }

    override fun clear() {
        prefs.edit().clear().commit()
        keys.deleteEntry(ALIAS)
    }

    private companion object { const val ALIAS = "chalker-links" }
}

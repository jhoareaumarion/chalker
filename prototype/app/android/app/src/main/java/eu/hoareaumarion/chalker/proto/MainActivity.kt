package eu.hoareaumarion.chalker.proto

import android.os.Bundle
import androidx.activity.enableEdgeToEdge
import com.getcapacitor.BridgeActivity

class MainActivity : BridgeActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        registerPlugin(ProtoPlugin::class.java)
        registerPlugin(LinksPlugin::class.java)
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
    }
}

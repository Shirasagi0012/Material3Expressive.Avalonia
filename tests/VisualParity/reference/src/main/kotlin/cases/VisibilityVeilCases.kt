@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.animation.*
import androidx.compose.animation.core.*
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class VisibilityVeilConfig(val parent: Boolean, val clipped: Boolean)

@ParitySuite("visibility-veil")
class VisibilityVeilCases {
    @ParityScenario("layer")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<VisibilityVeilConfig>()
        var visible by mutableStateOf(false)
        var present = false
        ComposeHost(writer, 112, 80).use { host ->
            host.mount {
                Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                    val enter = unveilIn(tween(160, easing = LinearEasing), Color(0xC0FF4000), config.parent) +
                        fadeIn(tween(160, easing = LinearEasing))
                    val exit = veilOut(tween(160, easing = LinearEasing), Color(0x80208000), config.parent) +
                        fadeOut(tween(160, easing = LinearEasing))
                    AnimatedVisibility(
                        visible,
                        enter = if (config.clipped) enter + expandIn(tween(160, easing = LinearEasing),
                            expandFrom = Alignment.Center) else enter,
                        exit = if (config.clipped) exit + shrinkOut(tween(160, easing = LinearEasing),
                            shrinkTowards = Alignment.Center) else exit
                    ) {
                        DisposableEffect(Unit) {
                            present = true
                            onDispose { present = false }
                        }
                        Box(Modifier.size(64.dp, 48.dp).background(Color.Blue))
                    }
                }
            }
            for (frame in 0..28) {
                val time = frame * 16_000L
                host.advanceTo(time)
                if (frame == 2) visible = true
                if (frame == 15) visible = false
                host.frame(time)
                if (frame !in listOf(0, 2, 3, 5, 8, 11, 13, 15, 16, 18, 21, 24, 27, 28)) continue
                val id = "frame-$frame"
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("motion", "visibility", null,
                    listOf(flag("present", present))))))
            }
        }
    }
}

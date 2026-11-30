@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.animation.AnimatedContent
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class AnimatedContentKeyConfig(val initialWidth: Int)

@ParitySuite("animated-content-key")
class AnimatedContentKeyCases {
    @ParityScenario("replace")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<AnimatedContentKeyConfig>()
        ComposeHost(writer, 160, 64).use { host ->
            var width by mutableIntStateOf(config.initialWidth)
            val page = Probe()
            host.mount {
                Box(Modifier.fillMaxSize().background(Color.White).padding(8.dp)) {
                    AnimatedContent(targetState = width, contentKey = { "calendar" }) { shown ->
                        Box(Modifier.size(shown.dp, 24.dp).then(page.modifier()).background(Color.Black))
                    }
                }
            }
            fun sample(id: String) {
                val measured = checkNotNull(page.coordinates).size.width.toDouble() / ComposeHost.RenderScale
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("page", "content", null, listOf(
                    number("width", measured, "dip", definition = "content.visible-width"))))))
            }
            host.frame(0); sample("initial")
            for ((time, size) in listOf(16000L to 40, 32000L to 84)) {
                host.advanceTo(time)
                width = size
                host.draw(); host.frame(time); sample("width-$size")
            }
        }
    }
}

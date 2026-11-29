@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.*
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class TextLayoutCallbackConfig(val kind: String)

@ParitySuite("text-layout-callback")
class TextLayoutCallbackCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<TextLayoutCallbackConfig>()
        var width by mutableIntStateOf(160)
        var text by mutableStateOf("Material layout")
        var calls = 0
        var last: TextLayoutResult? = null
        val callback: (TextLayoutResult) -> Unit = { calls++; last = it }
        val autoSize = if (config.kind == "auto-size") TextAutoSize.StepBased(12.sp, 24.sp, 2.sp) else null
        ComposeHost(writer, 220, 110).use { host ->
            host.mount {
                val font = remember { CaseDefaults.font(writer) }
                Box(Modifier.fillMaxSize().background(Color.White)) {
                    Text(text, Modifier.size(width.dp, 80.dp), autoSize = autoSize,
                        minLines = if (config.kind == "min-lines") 3 else 1,
                        maxLines = if (config.kind == "ellipsis") 1 else 4,
                        overflow = if (config.kind == "ellipsis") TextOverflow.Ellipsis else TextOverflow.Clip,
                        style = TextStyle(fontFamily = font, fontSize = 16.sp, letterSpacing = 0.sp, color = Color.Black),
                        onTextLayout = callback)
                }
            }
            val density = ComposeHost.RenderScale.toDouble()
            fun sample(id: String) {
                val layout = checkNotNull(last)
                val readings = listOf(
                    number("callbacks", calls.toDouble(), "count", definition = "text.layout-callback-count"),
                    number("lines", layout.lineCount.toDouble(), "count", definition = "text.lineCount"),
                    number("width", layout.size.width / density, "dip", definition = "text.layout-width"),
                    number("height", layout.size.height / density, "dip", definition = "text.layout-height"),
                    number("first", layout.firstBaseline / density, "dip", definition = "text.first-baseline"),
                    number("last", layout.lastBaseline / density, "dip", definition = "text.last-baseline"),
                    flag("ellipsis", layout.isLineEllipsized(layout.lineCount - 1), definition = "text.last-line-ellipsized"))
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("text", "text", null, readings))))
            }
            host.frame(0); sample("initial")
            host.advanceTo(16000); width = 73; host.frame(16000); sample("narrow")
            host.advanceTo(32000); text = "One\nTwo"; host.frame(32000); sample("edit")
            host.frame(48000); sample("idle")
        }
    }
}

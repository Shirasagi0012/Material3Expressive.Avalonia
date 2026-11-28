@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable
data class MaterialTextLineConfig(val text: String, val minLines: Int, val lineHeight: Double? = null,
    val heightLimit: Double? = null, val rtl: Boolean = false)

@ParitySuite("material-text-lines")
class MaterialTextLineCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<MaterialTextLineConfig>()
        var minLines by mutableIntStateOf(c.minLines)
        var height = 0
        var lines = 0
        ComposeHost(writer, 240, 160).use { host ->
            host.mount {
                val font = remember { CaseDefaults.font(writer) }
                Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.TopCenter) {
                    CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                        Text(c.text, Modifier.width(160.dp).heightIn(max = c.heightLimit?.toFloat()?.dp ?: Dp.Infinity)
                            .background(Color(0xFFD3D3D3)).onGloballyPositioned { height = it.size.height },
                            minLines = minLines, onTextLayout = { lines = it.lineCount },
                            style = TextStyle(fontFamily = font, fontSize = 16.sp, letterSpacing = 0.sp, color = Color.Black,
                                lineHeight = c.lineHeight?.toFloat()?.sp ?: TextUnit.Unspecified))
                    }
                }
            }
            host.frame(0)
            fun sample(id: String) = writer.submit(host.snapshot(id, id, listOf(ProbePoint("text", "text", null, listOf(
                number("height", height.toDouble() / ComposeHost.RenderScale, "dip", definition = "text.height"),
                number("lines", lines.toDouble(), "count", definition = "text.lineCount"))))))
            sample("initial")
            host.advanceTo(16000); minLines = 1; writer.record(16000, "mutation", "minimum one line")
            host.draw(); host.frame(16000); sample("one-line-minimum")
        }
    }
}

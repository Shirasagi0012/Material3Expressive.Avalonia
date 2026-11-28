@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.*
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class TextAutoSizeConfig(val text: String, val maxLines: Int = 1, val ellipsis: Boolean = false,
    val rich: Boolean = false, val step: Double = 2.0)

@ParitySuite("text-auto-size")
class TextAutoSizeCases {
    @ParityScenario("fit")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<TextAutoSizeConfig>()
        var width by mutableIntStateOf(160)
        var result: TextLayoutResult? = null
        ComposeHost(writer, 260, 130).use { host ->
            host.mount {
                val font = remember { CaseDefaults.font(writer) }
                Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.TopCenter) {
                    val text = buildAnnotatedString {
                        if (c.rich) { withStyle(SpanStyle(fontSize = 18.sp)) { append("Fixed") }; append(c.text.drop(5)) }
                        else append(c.text)
                    }
                    Text(text, Modifier.size(width.dp, 50.dp).background(Color(0xFFD3D3D3)),
                        maxLines = c.maxLines, softWrap = c.maxLines > 1,
                        overflow = if (c.ellipsis) TextOverflow.Ellipsis else TextOverflow.Clip,
                        autoSize = TextAutoSize.StepBased(10.sp, 34.sp, c.step.toFloat().sp),
                        style = TextStyle(fontFamily = font, fontSize = 16.sp, letterSpacing = 0.sp, color = Color.Black),
                        onTextLayout = { result = it })
                }
            }
            host.frame(0)
            fun sample(id: String) {
                val layout = checkNotNull(result)
                val points = listOf(ProbePoint("text", "text", null, listOf(
                    number("font", layout.layoutInput.style.fontSize.value.toDouble(), "dip", definition = "text-auto-size.base-font"),
                    number("lines", layout.lineCount.toDouble(), "count", definition = "text.lineCount"),
                    flag("ellipsized", layout.isLineEllipsized(layout.lineCount - 1), definition = "text.last-line-ellipsized"))))
                writer.submit(host.snapshot(id, id, points))
            }
            sample("initial")
            host.advanceTo(16000); width = 92; writer.record(16000, "mutation", "narrow"); host.frame(16000); sample("narrow")
            host.advanceTo(32000); width = 220; writer.record(32000, "mutation", "wide"); host.frame(32000); sample("wide")
        }
    }
}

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
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.style.LineHeightStyle
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable
data class MaterialTextLineConfig(val text: String, val minLines: Int, val lineHeight: Double? = null,
    val heightLimit: Double? = null, val rtl: Boolean = false, val topRatio: Float? = null, val trim: String = "Both",
    val fontSize: Float = 16f, val letterSpacing: Float = 0f, val width: Double? = 160.0)

@ParitySuite("material-text-lines")
class MaterialTextLineCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<MaterialTextLineConfig>()
        var minLines by mutableIntStateOf(c.minLines)
        var height = 0
        lateinit var layout: TextLayoutResult
        val lineStyle = c.topRatio?.let {
            val trim = when (c.trim) {
                "None" -> LineHeightStyle.Trim.None
                "Both" -> LineHeightStyle.Trim.Both
                "FirstLineTop" -> LineHeightStyle.Trim.FirstLineTop
                "LastLineBottom" -> LineHeightStyle.Trim.LastLineBottom
                else -> error("Unknown trim ${c.trim}")
            }
            LineHeightStyle(LineHeightStyle.Alignment(it), trim)
        }
        ComposeHost(writer, 240, 160).use { host ->
            host.mount {
                val font = remember { CaseDefaults.font(writer) }
                Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = if (c.width == null) Alignment.TopStart else Alignment.TopCenter) {
                    CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                        val width = c.width?.let { Modifier.width(it.dp) } ?: Modifier
                        Text(c.text, width.heightIn(max = c.heightLimit?.toFloat()?.dp ?: Dp.Infinity)
                            .background(Color(0xFFD3D3D3)).onGloballyPositioned { height = it.size.height },
                            minLines = minLines, onTextLayout = { layout = it },
                            style = TextStyle(fontFamily = font, fontSize = c.fontSize.sp, letterSpacing = c.letterSpacing.sp, color = Color.Black,
                                lineHeight = c.lineHeight?.toFloat()?.sp ?: TextUnit.Unspecified, lineHeightStyle = lineStyle))
                    }
                }
            }
            host.frame(0)
            fun sample(id: String) {
                val scale = ComposeHost.RenderScale.toDouble()
                val fields = mutableListOf(number("height", height / scale, "dip", definition = "text.height"),
                    number("lines", layout.lineCount.toDouble(), "count", definition = "text.lineCount"))
                if (lineStyle != null) {
                    fields.add(number("first", layout.firstBaseline / scale, "dip", definition = "text.first-baseline"))
                    fields.add(number("last", layout.lastBaseline / scale, "dip", definition = "text.last-baseline"))
                    fields.add(number("top", layout.getLineTop(0) / scale, "dip"))
                    fields.add(number("bottom", layout.getLineBottom(layout.lineCount - 1) / scale, "dip"))
                    if (c.width == null) {
                        fields.add(number("lineLeft", layout.getLineLeft(0) / scale, "dip"))
                        fields.add(number("glyphLeft", layout.getBoundingBox(0).left / scale, "dip"))
                        fields.add(number("paragraphWidth", layout.size.width / scale, "dip"))
                    }
                }
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("text", "text", null, fields))))
            }
            sample("initial")
            host.advanceTo(16000); minLines = 1; writer.record(16000, "mutation", "minimum one line")
            host.draw(); host.frame(16000); sample("one-line-minimum")
        }
    }
}

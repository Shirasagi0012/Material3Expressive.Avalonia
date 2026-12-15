@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.style.ResolvedTextDirection
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDirection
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
        val rtl = config.kind == "geometry-rtl"
        val (initial, edited) = when (config.kind) {
            "geometry-rtl" -> "שלום עולם טוב" to "יום\nטוב"
            "geometry-cluster" -> "Ae\u0301\u0308B" to "A😀B"
            "geometry-bidi" -> "AאבCD" to "ABאבC"
            "geometry-ligature" -> "office" to "affair"
            else -> "Material layout" to "One\nTwo"
        }
        var text by mutableStateOf(initial)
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
                        style = TextStyle(fontFamily = font, fontSize = 16.sp, letterSpacing = 0.sp, color = Color.Black,
                            lineHeight = if (config.kind == "geometry-height") 24.sp else TextUnit.Unspecified,
                            textDirection = if (rtl) TextDirection.Rtl else TextDirection.Unspecified,
                            textAlign = if (config.kind == "geometry-center") TextAlign.Center else TextAlign.Unspecified),
                        onTextLayout = callback)
                }
            }
            val density = ComposeHost.RenderScale.toDouble()
            fun sample(id: String) {
                val layout = checkNotNull(last)
                val readings = mutableListOf(
                    number("callbacks", calls.toDouble(), "count", definition = "text.layout-callback-count"),
                    number("lines", layout.lineCount.toDouble(), "count", definition = "text.lineCount"),
                    number("width", layout.size.width / density, "dip", definition = "text.layout-width"),
                    number("height", layout.size.height / density, "dip", definition = "text.layout-height"),
                    number("first", layout.firstBaseline / density, "dip", definition = "text.first-baseline"),
                    number("last", layout.lastBaseline / density, "dip", definition = "text.last-baseline"),
                    flag("ellipsis", layout.isLineEllipsized(layout.lineCount - 1), definition = "text.last-line-ellipsized"))
                if (config.kind.startsWith("geometry")) {
                    val line = layout.lineCount - 1
                    val start = layout.getLineStart(line)
                    val offset = start + 1
                    val box = layout.getBoundingBox(offset)
                    val cursor = layout.getCursorRect(offset)
                    val range = layout.getPathForRange(start, offset + 1).getBounds()
                    val word = layout.getWordBoundary(offset)
                    val point = Offset(box.left + box.width * .25f, box.center.y)
                    fun dip(key: String, value: Float) {
                        readings += number(key, value / density, "dip", definition = "text.geometry.$key")
                    }
                    fun index(key: String, value: Int) {
                        readings += number(key, value.toDouble(), "utf16", definition = "text.geometry.$key")
                    }
                    index("start", start)
                    index("firstEnd", layout.getLineEnd(0))
                    index("firstVisibleEnd", layout.getLineEnd(0, visibleEnd = true))
                    index("wordStart", word.start)
                    index("wordEnd", word.end)
                    index("hit", layout.getOffsetForPosition(point))
                    dip("lineLeft", layout.getLineLeft(line))
                    dip("lineRight", layout.getLineRight(line))
                    dip("lineTop", layout.getLineTop(line))
                    dip("lineBottom", layout.getLineBottom(line))
                    dip("boxLeft", box.left)
                    dip("boxRight", box.right)
                    dip("boxTop", box.top)
                    dip("boxBottom", box.bottom)
                    dip("cursorX", cursor.left)
                    dip("cursorTop", cursor.top)
                    dip("cursorBottom", cursor.bottom)
                    dip("rangeLeft", range.left)
                    dip("rangeRight", range.right)
                    dip("rangeTop", range.top)
                    dip("rangeBottom", range.bottom)
                    val interior = layout.getBoundingBox(offset + 1)
                    dip("nextLeft", interior.left)
                    dip("nextRight", interior.right)
                    dip("nextPrimary", layout.getHorizontalPosition(offset + 1, true))
                    dip("nextSecondary", layout.getHorizontalPosition(offset + 1, false))
                    dip("endX", layout.getCursorRect(text.length).left)
                    readings += number("below", layout.getLineForVerticalPosition(layout.size.height + 1f).toDouble(),
                        "index", definition = "text.geometry.below")
                    readings += number("atStart", layout.getLineForOffset(start).toDouble(), "index", definition = "text.geometry.atStart")
                    readings += flag("nextRtl", layout.getBidiRunDirection(offset + 1) == ResolvedTextDirection.Rtl,
                        definition = "text.geometry.nextRtl")
                }
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("text", "text", null, readings))))
            }
            host.frame(0); sample("initial")
            host.advanceTo(16000); width = 73; host.frame(16000); sample("narrow")
            host.advanceTo(32000); text = edited; host.frame(32000); sample("edit")
            host.frame(48000); sample("idle")
        }
    }
}

@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.modifiers.TextAutoSizeLayoutScope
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
    val rich: Boolean = false, val step: Double = 2.0, val custom: Boolean = false, val relative: String? = null)

@ParitySuite("text-auto-size")
class TextAutoSizeCases {
    @ParityScenario("fit")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<TextAutoSizeConfig>()
        var width by mutableIntStateOf(160)
        var baseSize by mutableIntStateOf(16)
        var result: TextLayoutResult? = null
        var trial: TextLayoutResult? = null
        val policy = if (c.custom) object : TextAutoSize {
            override fun equals(other: Any?) = this === other
            override fun hashCode() = System.identityHashCode(this)
            override fun TextAutoSizeLayoutScope.getFontSize(constraints: Constraints, text: AnnotatedString): TextUnit {
                val bounds = if (c.rich) constraints.copy(minWidth = 0, maxWidth = constraints.maxWidth * 3 / 4) else constraints
                fun overflows(result: TextLayoutResult) = if (c.ellipsis) result.isLineEllipsized(result.lineCount - 1)
                    else result.hasVisualOverflow
                if (c.relative == "custom") {
                    trial = performLayout(bounds, text, 1.5.em)
                    return .75.em
                }
                val large = performLayout(bounds, text, 28.sp)
                trial = large
                if (!overflows(large)) return 28.sp
                return if (overflows(performLayout(bounds, text, 18.sp))) 12.sp else 18.sp
            }
        } else when(c.relative) {
            "bounds" -> TextAutoSize.StepBased(.5.em, 1.25.em, 1.sp)
            "step" -> TextAutoSize.StepBased(9.sp, 32.sp, .125.em)
            "mixed" -> TextAutoSize.StepBased(1.5.em, 12.sp, 2.sp)
            else -> TextAutoSize.StepBased(10.sp, 34.sp, c.step.toFloat().sp)
        }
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
                        autoSize = policy,
                        style = TextStyle(fontFamily = font, fontSize = baseSize.sp, letterSpacing = 0.sp, color = Color.Black),
                        onTextLayout = { result = it })
                }
            }
            host.frame(0)
            fun sample(id: String) {
                val layout = checkNotNull(result)
                val readings = mutableListOf(
                    number("font", layout.layoutInput.style.fontSize.value.toDouble(), "dip", definition = "text-auto-size.base-font"),
                    number("lines", layout.lineCount.toDouble(), "count", definition = "text.lineCount"),
                    flag("ellipsized", layout.isLineEllipsized(layout.lineCount - 1), definition = "text.last-line-ellipsized"))
                trial?.let {
                    readings.add(number("trial-lines", it.lineCount.toDouble(), "count", definition = "text-auto-size.trial.lines"))
                    readings.add(flag("trial-overflow", it.hasVisualOverflow, definition = "text-auto-size.trial.overflow"))
                    readings.add(flag("trial-ellipsized", it.isLineEllipsized(it.lineCount - 1), definition = "text-auto-size.trial.ellipsized"))
                }
                val points = listOf(ProbePoint("text", "text", null, readings))
                writer.submit(host.snapshot(id, id, points))
            }
            sample("initial")
            host.advanceTo(16000); width = 92; writer.record(16000, "mutation", "narrow"); host.frame(16000); sample("narrow")
            host.advanceTo(32000); width = 220; writer.record(32000, "mutation", "wide"); host.frame(32000); sample("wide")
            if (c.relative != null) {
                host.advanceTo(48000); baseSize = 24; writer.record(48000, "mutation", "style"); host.frame(48000); sample("style")
            }
        }
    }
}

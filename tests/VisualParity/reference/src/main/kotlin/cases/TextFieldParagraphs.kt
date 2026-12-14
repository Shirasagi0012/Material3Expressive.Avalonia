@file:OptIn(androidx.compose.foundation.ExperimentalFoundationApi::class, androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.ui.ExperimentalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.input.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.SaverScope
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.*
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDirection
import androidx.compose.ui.unit.*

internal suspend fun captureTextFieldParagraphs(writer: CaptureWriter) {
    val outlined = writer.readConfig<StateTextConfig>().outlined
    var state by mutableStateOf(TextFieldState("ABCDEF"))
    var output by mutableStateOf<OutputTransformation?>(null)
    var limits by mutableStateOf<TextFieldLineLimits>(TextFieldLineLimits.Default)
    val probe = Probe()
    val scope = object : SaverScope { override fun canBeSaved(value: Any) = true }
    ComposeHost(writer, 360, 240).use { host ->
        host.mount {
            val family = remember { CaseDefaults.font(writer) }
            val style = TextStyle(fontFamily = family, fontSize = 16.sp, fontWeight = FontWeight.Normal,
                color = Color.Black, lineHeight = 24.sp, letterSpacing = 0.sp)
            MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                    val modifier = probe.modifier().width(280.dp)
                    if (outlined) OutlinedTextField(state, modifier, textStyle = style, outputTransformation = output, lineLimits = limits)
                    else TextField(state, modifier, textStyle = style, outputTransformation = output, lineLimits = limits)
                }
            }
        }

        val frames = listOf("initial", "middle", "outer", "restore", "direction", "insert", "lines", "clear", "trailing", "wrap", "single", "single-reset", "justify")
        for (frame in 0..(2 * frames.lastIndex)) {
            val time = frame * 16000L
            host.advanceTo(time)
            when (frame) {
                1 -> state.edit { addStyle(ParagraphStyle(textAlign = TextAlign.Center), 2, 4) }
                3 -> state.edit {
                    addStyle(ParagraphStyle(textAlign = TextAlign.End, lineHeight = 30.sp), 0, length)
                    addStyle(SpanStyle(fontWeight = FontWeight.Bold), 2, 4)
                }
                5 -> {
                    val saved = with(TextFieldState.Saver) { checkNotNull(scope.save(state)) }
                    state = checkNotNull(TextFieldState.Saver.restore(saved))
                }
                7 -> output = OutputTransformation {
                    addStyle(ParagraphStyle(textDirection = TextDirection.Rtl, textAlign = TextAlign.Start), length - 2, length)
                }
                9 -> state.edit { insert(4, "X") }
                11 -> {
                    output = null
                    state = TextFieldState("Top\nBottom\nEnd")
                    state.edit { addStyle(ParagraphStyle(textAlign = TextAlign.Center, lineHeight = 32.sp), 0, 10) }
                }
                13 -> state.edit { getParagraphStyles(TextRange(0, length)).forEach { removeStyle(it) } }
                15 -> {
                    state = TextFieldState("LeadTail\n")
                    state.edit { addStyle(ParagraphStyle(textAlign = TextAlign.End, lineHeight = 28.sp), 4, length) }
                }
                17 -> {
                    state = TextFieldState("LeadA long piece of text with a few short words for wrapping.")
                    state.edit { addStyle(ParagraphStyle(textAlign = TextAlign.Center, lineHeight = 26.sp), 4, length) }
                }
                19 -> {
                    limits = TextFieldLineLimits.SingleLine
                    state = TextFieldState("HelloWorld")
                    state.edit { addStyle(ParagraphStyle(textAlign = TextAlign.Center), 0, 5) }
                }
                21 -> {
                    limits = TextFieldLineLimits.Default
                    state = TextFieldState("HelloWorld")
                    state.edit { addStyle(ParagraphStyle(textAlign = TextAlign.Center), 0, 5) }
                }
                23 -> {
                    state = TextFieldState("LeadA long piece of text with a few short words for wrapping.")
                    state.edit { addStyle(ParagraphStyle(textAlign = TextAlign.Justify), 4, length) }
                }
            }
            host.frame(time)
            if (frame % 2 != 0) continue
            val id = frames[frame / 2]
            val semantics = checkNotNull(editorSemantics(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode"))))
            val layouts = mutableListOf<TextLayoutResult>()
            check(semantics[SemanticsActions.GetTextLayoutResult].action!!.invoke(layouts))
            val layout = layouts.single()
            val scale = ComposeHost.RenderScale.toDouble()
            val paragraphs = state.textStyles.getParagraphStyles(TextRange(0, state.text.length))
            val fields = mutableListOf(
                text("raw", state.text.toString(), "text", "editor.text"),
                text("ranges", paragraphs.sortedBy { it.start }.joinToString("|") { "${it.start}..${it.end}" }, "text", "editor.paragraph-ranges"),
                number("count", layout.lineCount.toDouble(), "count")
            )
            repeat(layout.lineCount) { i ->
                val left = layout.getLineLeft(i)
                val top = layout.getLineTop(i)
                val height = layout.getLineBottom(i) - top
                fields.add(number("start$i", layout.getLineStart(i).toDouble(), "utf16"))
                fields.add(number("end$i", layout.getLineEnd(i).toDouble(), "utf16"))
                fields.add(number("left$i", left / scale, "dip"))
                fields.add(number("width$i", (layout.getLineRight(i) - left) / scale, "dip"))
                fields.add(number("top$i", top / scale, "dip"))
                fields.add(number("baseline$i", layout.getLineBaseline(i) / scale, "dip"))
                fields.add(number("height$i", height / scale, "dip"))
                fields.add(number("hit$i", layout.getOffsetForPosition(Offset(left + 8f * scale.toFloat(), top + height / 2)).toDouble(), "utf16"))
            }
            writer.submit(host.snapshot(id, id, listOf(ProbePoint("field", "editor", null, fields))))
        }
    }
}

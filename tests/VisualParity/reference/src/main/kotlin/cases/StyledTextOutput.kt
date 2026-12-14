@file:OptIn(androidx.compose.foundation.ExperimentalFoundationApi::class, androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.ui.ExperimentalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.input.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.SaverScope
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.input.key.*
import androidx.compose.ui.platform.*
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.*
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.*
import java.awt.datatransfer.DataFlavor
import kotlinx.serialization.Serializable

@Serializable data class StyledOutputConfig(val kind: String, val cluster: String? = null, val draft: Boolean = false)

internal suspend fun captureStyledTextOutput(writer: CaptureWriter) {
    val c = writer.readConfig<StyledOutputConfig>()
    val navigation = c.cluster == "navigation" || c.cluster == "navigation-prefix"
    var state by mutableStateOf(TextFieldState("ABC123"))
    val requester = FocusRequester()
    val probe = Probe()
    val red = Color(0xFFB52438)
    val blue = Color(0xFF12638B)
    val input = if (!c.draft) null else InputTransformation {
        if (asCharSequence().last() == '!') revertAllChanges()
        else if (asCharSequence().last() == 'x') addStyle(SpanStyle(color = blue), length - 1, length)
    }
    val booking = OutputTransformation {
        if (length > 3) {
            addStyle(SpanStyle(fontWeight = FontWeight.Bold, color = red), 3, length)
            insert(3, "-")
        }
    }
    var output by mutableStateOf<OutputTransformation?>(null)
    var entry: ClipEntry? = null
    // Headless AWT has no system clipboard. The editor still handles the real Ctrl+C event.
    val clipboard = object : Clipboard {
        override suspend fun getClipEntry() = entry
        override suspend fun setClipEntry(clipEntry: ClipEntry?) { entry = clipEntry }
    }
    ComposeHost(writer, 360, 144).use { host ->
        host.mount {
            val family = remember { CaseDefaults.font(writer) }
            val style = TextStyle(fontFamily = family, fontSize = 16.sp, fontWeight = FontWeight.Normal,
                color = Color.Black, lineHeight = 24.sp, letterSpacing = if (navigation || c.cluster == "selection") 0.sp else .5.sp)
            CompositionLocalProvider(LocalClipboard provides clipboard) {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                        val modifier = probe.modifier().width(280.dp).focusRequester(requester)
                        when (c.kind) {
                            "search" -> SearchBarDefaults.InputField(state, rememberSearchBarState(), {}, modifier,
                                textStyle = style, outputTransformation = output,
                                colors = SearchBarDefaults.inputFieldColors(cursorColor = Color.Transparent))
                            "outlined" -> OutlinedTextField(state, modifier, inputTransformation = input, textStyle = style, outputTransformation = output,
                                lineLimits = TextFieldLineLimits.SingleLine, colors = OutlinedTextFieldDefaults.colors(cursorColor = Color.Transparent))
                            else -> TextField(state, modifier, inputTransformation = input, textStyle = style, outputTransformation = output,
                                lineLimits = TextFieldLineLimits.SingleLine, colors = TextFieldDefaults.colors(cursorColor = Color.Transparent))
                        }
                    }
                }
            }
        }
        fun sample(id: String, time: Long, copied: String? = null) {
            host.frame(time)
            val semantics = editorSemantics(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode")))
                ?: error("Missing editor semantics")
            val layouts = mutableListOf<TextLayoutResult>()
            check(semantics[SemanticsActions.GetTextLayoutResult].action!!.invoke(layouts))
            val layout = layouts.single()
            val input = layout.layoutInput
            val styles = input.text.indices.map { index ->
                val span = input.text.spanStyles.fold(input.style.toSpanStyle()) { style, range ->
                    if (index in range.start until range.end) style.merge(range.item) else style
                }
                "${checkNotNull(span.fontWeight).weight}@${span.color.toArgb().toUInt().toString(16).padStart(8, '0')}"
            }
            val selection = semantics[SemanticsProperties.TextSelectionRange]
            val scale = ComposeHost.RenderScale.toDouble()
            val readings = mutableListOf(
                text("raw", state.text.toString(), "text", "editor.text"),
                text("display", semantics[SemanticsProperties.EditableText].text, "text", "editor.display"),
                number("rawStart", state.selection.start.toDouble(), "utf16"),
                number("rawEnd", state.selection.end.toDouble(), "utf16"),
                number("displayStart", selection.start.toDouble(), "utf16"),
                number("displayEnd", selection.end.toDouble(), "utf16"),
                text("stylePerUtf16", styles.joinToString("|"), "text", "text.resolved-weight-argb"),
                number("lineWidth", (layout.getLineRight(0) - layout.getLineLeft(0)) / scale, definition = "text.advance-width"),
                number("baseline", layout.firstBaseline / scale, definition = "text.first-baseline")
            )
            if (navigation) readings += number("caretX", layout.getCursorRect(selection.end).left / scale, "dip", definition = "text.caret-left")
            if (c.cluster != null) readings.add(text("codeUnits", state.text.toString().toCharArray()
                .joinToString(" ") { it.code.toString(16).padStart(4, '0') }, "text", "editor.utf16-units"))
            if (c.draft) {
                val spans = state.textStyles.getSpanStyles(TextRange(0, state.text.length))
                readings += text("spans", spans.joinToString("|") { "${it.start}..${it.end}" }, "text", "editor.style-ranges")
                readings += flag("canUndo", state.undoState.canUndo)
                readings += flag("canRedo", state.undoState.canRedo)
            }
            if (copied != null) readings.add(text("clipboard", copied, "text", "clipboard.plain-text"))
            writer.submit(host.snapshot(id, id, listOf(ProbePoint("field", "editor", null, readings))))
        }
        if (navigation) {
            val prefix = c.cluster == "navigation-prefix"
            if (prefix) output = OutputTransformation { insert(0, "$") }
            captureClusterNavigation(host, state, requester, prefix) { id, time -> sample(id, time) }
            return
        }
        if (c.cluster == "selection") {
            sample("initial", 0)
            host.advanceTo(16000)
            requester.requestFocus()
            host.frame(16000)
            var time = 16000L
            for (mode in listOf("plain", "formatted", "mouse")) {
                if (mode == "formatted") output = OutputTransformation { insert(0, "$") }
                if (mode == "mouse") host.input("move", Offset(100f, 72f))
                for ((id, text, range) in listOf(
                    Triple("first", "office", TextRange(1, 2)), Triple("middle", "office", TextRange(3, 2)),
                    Triple("whole", "office", TextRange(1, 4)), Triple("base", "Ae\u0301B", TextRange(1, 2)),
                    Triple("mark", "Ae\u0301B", TextRange(3, 2)), Triple("combined", "Ae\u0301B", TextRange(1, 3))
                )) {
                    time += 16000
                    host.advanceTo(time)
                    state.edit { replace(0, length, text); selection = range }
                    sample(if (mode == "plain") id else "$mode-$id", time)
                }
            }
            return
        }
        if (c.draft) {
            val scope = object : SaverScope { override fun canBeSaved(value: Any) = true }
            for (frame in 0..24) {
                val time = frame * 16000L
                host.advanceTo(time)
                when (frame) {
                    2 -> state.edit {
                        addStyle(SpanStyle(fontWeight = FontWeight.Bold), TextRange(0, 3), ExpandPolicy.AtBoth)
                        addStyle(SpanStyle(color = red), 1, 5)
                    }
                    4, 12 -> {
                        val saved = with(TextFieldState.Saver) { checkNotNull(scope.save(state)) }
                        state = checkNotNull(TextFieldState.Saver.restore(saved))
                    }
                    6 -> state.edit { insert(0, "A"); placeCursorAtEnd() }
                    8 -> requester.requestFocus()
                    10 -> host.typeCharacter('x')
                    14 -> host.typeCharacter('!')
                    16 -> state.undoState.undo()
                    18 -> state.undoState.redo()
                    20 -> state.edit { removeStyle(getSpanStyles(TextRange(0, length)).first()) }
                    22 -> output = booking
                    24 -> state.edit { replace(2, 4, "W") }
                }
                if (frame % 2 == 0) sample("frame-$frame", time) else host.frame(time)
            }
            return
        }
        if (c.cluster != null) {
            val original = if (c.cluster == "marks") "Ae\u0301\u0308B" else "A😀B"
            state.setTextAndPlaceCursorAtEnd(original)
            output = OutputTransformation {
                if (asCharSequence().toString() != original) return@OutputTransformation
                if (c.cluster == "marks") {
                    addStyle(SpanStyle(color = red), 2, 3)
                    addStyle(SpanStyle(color = blue), 3, 4)
                } else {
                    val start = if (c.cluster == "high") 1 else 2
                    addStyle(SpanStyle(fontWeight = FontWeight.Bold, color = red), start, start + 1)
                }
            }
            sample("styled", 0)
            for ((time, x) in listOf(16000L to 71, 640000L to 79)) {
                host.advanceTo(time)
                state.setTextAndPlaceCursorAtEnd(original)
                host.draw()
                val point = Offset(x.toFloat(), 72f)
                host.input("move", point)
                host.input("down", point)
                host.input("up", point)
                sample("click-$x", time)
                host.advanceTo(time + 16000)
                host.scene.sendKeyEvent(KeyEvent(Key.Delete, KeyEventType.KeyDown))
                host.scene.sendKeyEvent(KeyEvent(Key.Delete, KeyEventType.KeyUp))
                sample("delete-$x", time + 16000)
            }
            return
        }
        sample("plain-code", 0)
        host.advanceTo(16000)
        output = booking
        sample("styled-code", 16000)
        host.advanceTo(32000)
        requester.requestFocus()
        state.edit { selection = TextRange(6, 0) }
        sample("reverse-selection", 32000)
        host.advanceTo(48000)
        host.scene.sendKeyEvent(KeyEvent(Key.C, KeyEventType.KeyDown, isCtrlPressed = true))
        host.scene.sendKeyEvent(KeyEvent(Key.C, KeyEventType.KeyUp, isCtrlPressed = true))
        host.scheduler.runCurrent()
        sample("copy", 48000, checkNotNull(entry?.asAwtTransferable?.getTransferData(DataFlavor.stringFlavor) as? String))
        host.advanceTo(64000)
        host.typeCharacter('X')
        sample("typed-replacement", 64000)
        host.advanceTo(80000)
        output = null
        state.setTextAndPlaceCursorAtEnd("WiWiWi")
        sample("plain-letters", 80000)
        host.advanceTo(96000)
        output = OutputTransformation {
            addStyle(SpanStyle(fontWeight = FontWeight.Bold), 0, 4)
            addStyle(SpanStyle(color = red), 2, 6)
            addStyle(SpanStyle(color = blue), 3, 5)
            addStyle(SpanStyle(fontWeight = FontWeight.Medium), 4, 6)
        }
        sample("overlap", 96000)
        host.advanceTo(112000)
        output = booking
        state.setTextAndPlaceCursorAtEnd("A😀BCD")
        sample("utf16", 112000)
    }
}

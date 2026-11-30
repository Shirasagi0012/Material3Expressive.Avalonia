@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.focusable
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.*

@ParitySuite("pane-focus")
class PaneFocusCases {
    @ParityScenario("tab")
    suspend fun capture(writer: CaptureWriter) {
        val hidden = PaneAdaptedValue.Hidden
        val open = ThreePaneScaffoldValue(PaneAdaptedValue.Expanded,
            PaneAdaptedValue.Levitated(Alignment.Center, scrim = { Box(Modifier.fillMaxSize()) }), hidden)
        val state = MutableThreePaneScaffoldState(open)
        val before = FocusRequester()
        val focused = BooleanArray(4)
        fun Modifier.target(index: Int, color: Color) =
            background(color).onFocusChanged { focused[index] = it.isFocused }.focusable()
        lateinit var scope: CoroutineScope
        ComposeHost(writer, 300, 148).use { host ->
            host.mount {
                scope = rememberCoroutineScope()
                Column(Modifier.fillMaxSize()) {
                    Box(Modifier.fillMaxWidth().height(24.dp).focusRequester(before).target(0, Color.Blue))
                    ListDetailPaneScaffold(PaneScaffoldDirective.Default, state, modifier = Modifier.fillMaxWidth().height(100.dp),
                        listPane = { AnimatedPane { Box(Modifier.fillMaxSize().target(2, Color(0xff808080))) } },
                        detailPane = { AnimatedPane { Box(Modifier.fillMaxSize().target(1, Color(0xff008000))) } })
                    Box(Modifier.fillMaxWidth().height(24.dp).target(3, Color.Red))
                }
            }
            host.frame(0)
            for (step in 1..7) {
                val time = step * 16000L
                host.advanceTo(time)
                when (step) {
                    1 -> before.requestFocus()
                    6 -> scope.launch { state.snapTo(ThreePaneScaffoldValue(PaneAdaptedValue.Expanded, hidden, hidden)) }
                    else -> {
                        val shift = step == 4 || step == 5
                        host.scene.sendKeyEvent(KeyEvent(Key.Tab, KeyEventType.KeyDown, isShiftPressed = shift))
                        host.scene.sendKeyEvent(KeyEvent(Key.Tab, KeyEventType.KeyUp, isShiftPressed = shift))
                    }
                }
                host.frame(time)
                writer.submit(host.snapshot("step-$step", "step-$step", listOf(ProbePoint("focus", "keyboard", null,
                    listOf(number("focused", focused.indexOf(true).toDouble(), "index"))))))
            }
        }
    }
}

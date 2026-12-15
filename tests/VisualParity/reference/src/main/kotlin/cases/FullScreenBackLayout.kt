@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.material3.internal.BackEventProgress
import androidx.compose.material3.internal.BasicEdgeToEdgeDialog
import androidx.compose.material3.internal.PredictiveBackState
import androidx.compose.material3.internal.SwipeEdge
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.DialogProperties
import kotlinx.coroutines.launch

// A layout-only probe. The pinned Skiko BasicEdgeToEdgeDialog creates a real
// PredictiveBackState but supplies no updates. Drive its public-to-the-module
// BackEventProgress input and invoke the actual private layout, never a copy.
// The ordinary public popup scenarios still cover focus, dismissal and IME.
internal class FullScreenBackLayout {
    private lateinit var back: PredictiveBackState
    private lateinit var collapse: () -> Unit
    private val setProgress by lazy {
        back.javaClass.getDeclaredMethod("setValue", BackEventProgress::class.java).apply { isAccessible = true }
    }
    private val layout = Class.forName("androidx.compose.material3.SearchBarKt").declaredMethods
        .single { it.name.startsWith("FullScreenSearchBarLayout-") && it.parameterCount == 15 }
        .apply { isAccessible = true }

    @Composable
    fun Mount(
        state: SearchBarState, contained: Boolean, modifier: Modifier, insets: @Composable () -> WindowInsets,
        input: @Composable () -> Unit, content: @Composable ColumnScope.() -> Unit,
    ) {
        state.expandsToFullScreen = true
        if (state.currentValue != SearchBarValue.Expanded) return
        val scope = rememberCoroutineScope()
        collapse = { scope.launch { state.animateToCollapsed() } }
        val colors = if (contained) SearchBarDefaults.containedColors(state) else SearchBarDefaults.colors()
        BasicEdgeToEdgeDialog(onDismissRequest = collapse, properties = DialogProperties()) { progress ->
            back = progress
            val results: @Composable ColumnScope.() -> Unit = {
                if (!contained) HorizontalDivider(color = colors.dividerColor)
                content()
            }
            layout.invoke(null, state, progress, input, PaddingValues(horizontal = if (contained) 8.dp else 0.dp),
                modifier, SearchBarDefaults.inputFieldShape, colors, 0f, 0f, insets(), contained, results, currentComposer, 0, 0)
        }
    }

    private fun send(event: BackEventProgress) {
        setProgress.invoke(back, event)
    }

    fun update(progress: Float, fromLeft: Boolean, touchY: Float) {
        send(BackEventProgress.InProgress(0f, touchY * ComposeHost.RenderScale, progress,
            if (fromLeft) SwipeEdge.Left else SwipeEdge.Right))
    }
    fun cancel() = send(BackEventProgress.NotRunning)
    fun commit() {
        send(BackEventProgress.Completed)
        collapse()
    }
}

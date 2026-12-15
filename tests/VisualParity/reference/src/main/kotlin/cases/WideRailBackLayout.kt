@file:OptIn(androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.animation.core.Animatable
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.material3.internal.PredictiveBack
import androidx.compose.material3.tokens.MotionSchemeKeyTokens
import androidx.compose.material3.tokens.NavigationRailExpandedTokens
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch

// The Skiko dialog has no native progress events. Feed the same samples as
// the Android callback to the pinned layout, without reimplementing its math.
// Only the already-expanded standalone branch participates in this probe.
internal class WideRailBackLayout(private val rtl: Boolean) {
    private val progress = Animatable(0f)
    private val edge = RailPredictiveBackState()
    private lateinit var scope: CoroutineScope
    private val layout = Class.forName("androidx.compose.material3.WideNavigationRailKt").declaredMethods
        .single { it.name.startsWith("ModalWideNavigationRailContent-") && it.parameterCount == 19 }
        .apply { isAccessible = true }

    @Composable
    fun Mount(state: WideNavigationRailState, header: @Composable () -> Unit, items: @Composable () -> Unit) {
        scope = rememberCoroutineScope()
        val motion = MotionSchemeKeyTokens.DefaultSpatial.value<Float>()
        val modal = remember(state) { ModalWideNavigationRailState(state, motion) }
        val colors = WideNavigationRailDefaults.colors()
        val shape = WideNavigationRailDefaults.modalExpandedShape
        val insets = WideNavigationRailDefaults.windowInsets
        ModalWideNavigationRailDialog(
            onDismissRequest = { scope.launch { state.collapse() } },
            properties = WideNavigationRailDefaults.ModalExpandedProperties,
            onPredictiveBack = ::sample,
            onPredictiveBackCancelled = ::cancel,
            predictiveBackState = edge,
        ) {
            Box(Modifier.fillMaxSize().imePadding()) {
                Scrim(contentDescription = "Close rail", alpha = { 1f }, color = colors.modalScrimColor,
                    onClick = { scope.launch { modal.collapse(); state.collapse() } })
                val dismiss: suspend () -> Unit = {
                    if (modal.targetValue == WideNavigationRailValue.Collapsed) state.collapse()
                }
                layout.invoke(null, true, true, progress, edge, dismiss, Modifier, modal, colors, shape,
                    NavigationRailExpandedTokens.ContainerWidthMaximum.value, header, insets, true,
                    WideNavigationRailDefaults.arrangement, WideNavigationRailDefaults.ContentPadding,
                    items, currentComposer, 0, 0)
            }
        }
    }

    fun update(raw: Float, left: Boolean) {
        edge.update(left, rtl)
        sample(PredictiveBack.transform(raw))
    }
    private fun sample(value: Float) { scope.launch { progress.snapTo(value) } }
    fun cancel() { scope.launch { progress.animateTo(0f) } }
}

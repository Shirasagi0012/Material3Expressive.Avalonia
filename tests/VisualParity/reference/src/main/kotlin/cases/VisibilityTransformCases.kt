@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class,
    androidx.compose.animation.core.ExperimentalDeferredTransitionApi::class)
package parity

import androidx.compose.animation.*
import androidx.compose.animation.core.*
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.TransformOrigin
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class VisibilityTransformConfig(val initial: Boolean, val commit: Boolean, val combined: Boolean, val interrupt: Boolean = false)

@ParitySuite("visibility-transform")
class VisibilityTransformCases {
    @ParityScenario("gesture")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<VisibilityTransformConfig>()
        val state = DeferredTransitionState(config.initial)
        var fraction by mutableFloatStateOf(.25f)
        var present = false
        lateinit var parent: DeferredTransition<Boolean>
        val manual = MutableTransform(offsetVelocityProvider = { Offset.Zero }) { size ->
            alpha = fraction
            offset = IntOffset((size.width * (1f - fraction)).toInt(), 0)
            if (config.combined) {
                scale = .5f
                transformOrigin = TransformOrigin(0f, 0f)
                veil = Color(0x80000000)
            }
        }
        ComposeHost(writer, 144, 64).use { host ->
            host.mount {
                parent = rememberDeferredTransition(state)
                Box(Modifier.fillMaxSize().background(Color.White)) {
                    val enter = fadeIn(tween(160, easing = LinearEasing)) +
                        slideIn(tween(160, easing = LinearEasing)) { IntOffset(it.width, 0) }
                    val exit = fadeOut(tween(160, easing = LinearEasing)) +
                        slideOut(tween(160, easing = LinearEasing)) { IntOffset(it.width, 0) }
                    parent.DeferredAnimatedVisibility(
                        visible = { it }, mutableTransform = manual,
                        enter = if (!config.combined) enter else enter +
                            scaleIn(tween(160, easing = LinearEasing), transformOrigin = TransformOrigin(0f, 0f)) +
                            unveilIn(tween(160, easing = LinearEasing)),
                        exit = if (!config.combined) exit else exit +
                            scaleOut(tween(160, easing = LinearEasing), transformOrigin = TransformOrigin(0f, 0f)) +
                            veilOut(tween(160, easing = LinearEasing))
                    ) {
                        DisposableEffect(Unit) {
                            present = true
                            onDispose { present = false }
                        }
                        Box(Modifier.size(64.dp, 48.dp).background(Color.Blue))
                    }
                }
            }
            for (frame in 0..46) {
                val time = frame * 16_000L
                host.advanceTo(time)
                if (config.interrupt) {
                    when (frame) {
                        2 -> state.animateTo(false)
                        7 -> state.defer(true)
                        10 -> fraction = .625f
                        12 -> if (config.commit) state.animateTo(true)
                        22 -> if (!config.commit) state.animateTo(false)
                    }
                } else when (frame) {
                    2 -> state.defer(!config.initial)
                    5 -> fraction = .625f
                    9 -> state.animateTo(if (config.commit) !config.initial else config.initial)
                }
                host.frame(time)
                if (!(config.interrupt && frame in listOf(7, 12, 14, 16, 18, 19, 23, 24, 26)) && frame !in listOf(0, 2, 3, 5, 6, 8, 9, 10, 11, 13, 15, 17, 20, 22, 28, 36, 46)) continue
                val id = "frame-$frame"
                fun describe(t: Transition<*>): String {
                    val values = t.animations.joinToString { a ->
                        "${a.label}=${a.value}[${a.animation.initialValue}->${a.animation.targetValue},${a.animation.durationNanos}]"
                    }
                    return "${t.currentState}->${t.targetState} $values " + t.transitions.joinToString { describe(it) }
                }
                writer.record(time, "channels", "${parent.playTimeNanos} ${describe(parent)}")
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("motion", "visibility", null, listOf(
                    flag("present", present), flag("current", parent.currentState),
                    flag("target", parent.targetState), flag("pending", state.pendingTargetState != null)
                )))))
            }
        }
    }
}

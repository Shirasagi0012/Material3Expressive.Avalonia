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
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class ContentTransformConfig(
    val manual: Boolean, val commit: Boolean, val interrupt: Boolean, val recover: Boolean
)

@ParitySuite("content-transform")
class ContentTransformCases {
    @ParityScenario("gesture")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<ContentTransformConfig>()
        val state = DeferredTransitionState(false)
        var fraction by mutableFloatStateOf(.25f)
        val present = mutableSetOf<Boolean>()
        val panel = Probe()
        lateinit var parent: DeferredTransition<Boolean>
        val gesture = MutableContentTransform(
            initialOffsetVelocityProvider = { Offset.Zero }, targetOffsetVelocityProvider = { Offset.Zero }
        ) {
            initialContentTransform { size ->
                if (config.manual) {
                    offset = IntOffset(-(size.width * fraction).toInt(), 0)
                    alpha = 1f - fraction
                }
            }
            targetContentTransform { size ->
                if (config.manual) {
                    offset = IntOffset((size.width * (1f - fraction)).toInt(), 0)
                    alpha = fraction
                }
            }
        }
        ComposeHost(writer, 144, 64).use { host ->
            host.mount {
                parent = rememberDeferredTransition(state)
                Box(Modifier.fillMaxSize().background(Color.White).padding(start = 32.dp)) {
                    parent.DeferredAnimatedContent(
                        modifier = panel.modifier(),
                        transitionSpec = {
                            val entering = if (config.recover) 640 else 160
                            val exiting = if (config.recover) 96 else 160
                            val slideEnter = slideIn(tween(entering, easing = LinearEasing)) { IntOffset(it.width, 0) }
                            val slideExit = slideOut(tween(exiting, easing = LinearEasing)) { IntOffset(-it.width, 0) }
                            val enter = if (config.recover) slideEnter
                                else slideEnter + fadeIn(tween(entering, easing = LinearEasing))
                            val exit = if (config.recover) slideExit
                                else slideExit + fadeOut(tween(exiting, easing = LinearEasing))
                            (enter togetherWith exit).using(null)
                        },
                        mutableTransformSpec = { if (config.manual || config.recover) gesture else null }
                    ) { second ->
                        DisposableEffect(second) {
                            present.add(second)
                            onDispose { present.remove(second) }
                        }
                        Box(Modifier.size(if (second) 88.dp else 48.dp, 32.dp)
                            .background(if (second) Color.Blue else Color.Red))
                    }
                }
            }
            for (frame in 0..72) {
                val time = frame * 16_000L
                host.advanceTo(time)
                if (config.interrupt) {
                    if (frame == 2) state.animateTo(true)
                    if (frame == (if (config.recover) 13 else 6)) state.defer(false)
                    if (frame == 10) fraction = .625f
                    if (frame == (if (config.recover) 24 else 11)) state.animateTo(false)
                } else when (frame) {
                    2 -> state.defer(true)
                    5 -> fraction = .625f
                    9 -> state.animateTo(config.commit)
                }
                host.frame(time)
                if (frame !in listOf(0, 2, 3, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 17, 20, 22, 24, 25, 26, 29, 36, 46, 54, 72)) continue
                val id = "frame-$frame"
                val width = checkNotNull(panel.coordinates).size.width.toDouble() / ComposeHost.RenderScale
                fun describe(t: Transition<*>): String {
                    val values = t.animations.joinToString { a ->
                        "${a.label}=${a.value}[${a.animation.initialValue}->${a.animation.targetValue},${a.animation.durationNanos}]"
                    }
                    return "${t.currentState}->${t.targetState} $values " + t.transitions.joinToString { describe(it) }
                }
                writer.record(time, "channels", "${parent.playTimeNanos} ${describe(parent)}")
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("pages", "content", null, listOf(
                    number("width", width, "dip", definition = "content.visible-width"),
                    flag("first", false in present), flag("second", true in present),
                    flag("target", parent.targetState), flag("pending", state.pendingTargetState != null)
                )))))
            }
        }
    }
}

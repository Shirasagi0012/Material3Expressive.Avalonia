@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideIn
import androidx.compose.animation.slideOut
import androidx.compose.ui.unit.IntOffset
import androidx.compose.animation.core.*
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable

@Serializable data class VisibilitySeekConfig(val entering: Boolean, val slide: Boolean)

@ParitySuite("visibility-seek")
class VisibilitySeekCases {
    @ParityScenario("redirect")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<VisibilitySeekConfig>()
        val state = SeekableTransitionState(0)
        var present = false
        lateinit var scope: CoroutineScope
        lateinit var progress: State<Float>
        lateinit var parent: Transition<Int>
        ComposeHost(writer, 96, 64).use { host ->
            host.mount {
                scope = rememberCoroutineScope()
                val transition = rememberTransition(state)
                parent = transition
                val spec = tween<Float>(100, easing = LinearEasing)
                progress = transition.animateFloat({ spec }) { it.toFloat() }
                Box(Modifier.fillMaxSize().background(Color.White)) {
                    transition.AnimatedVisibility(
                        visible = { (it != 0) == config.entering },
                        enter = if (config.slide) fadeIn(spec) +
                            slideIn(tween(100, easing = LinearEasing)) { IntOffset(it.width / 2, 0) } else fadeIn(spec),
                        exit = if (config.slide) fadeOut(spec) +
                            slideOut(tween(100, easing = LinearEasing)) { IntOffset(it.width / 2, 0) } else fadeOut(spec)
                    ) {
                        DisposableEffect(Unit) {
                            present = true
                            onDispose { present = false }
                        }
                        Box(Modifier.size(64.dp, 48.dp).background(Color.Blue))
                    }
                }
            }
            for (frame in 0..22) {
                val time = frame * 16_000L
                host.advanceTo(time)
                when (frame) {
                    2 -> scope.launch { state.seekTo(.25f, 1) }
                    6 -> scope.launch { state.seekTo(.5f, 2) }
                    14 -> scope.launch { state.animateTo() }
                }
                host.frame(time)
                if (frame !in listOf(0, 2, 3, 5, 6, 7, 8, 10, 11, 12, 13, 15, 17, 19, 22)) continue
                val id = "frame-$frame"
                fun describe(t: Transition<*>): String {
                    val values = t.animations.joinToString { a ->
                        "${a.label}=${a.value}[${a.animation.initialValue}->${a.animation.targetValue},${a.animation.durationNanos}]"
                    }
                    return "${t.currentState}->${t.targetState} $values " + t.transitions.joinToString { describe(it) }
                }
                writer.record(time, "channels", "${parent.playTimeNanos} ${describe(parent)}")
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("motion", "visibility", null, listOf(
                    flag("present", present), number("fraction", state.fraction.toDouble(), "ratio"),
                    number("progress", progress.value.toDouble(), "ratio"),
                    number("duration", parent.totalDurationNanos / 1e6, "ms")
                )))))
            }
        }
    }
}

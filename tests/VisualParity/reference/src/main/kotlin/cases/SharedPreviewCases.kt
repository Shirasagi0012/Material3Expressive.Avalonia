@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class,
    androidx.compose.animation.core.ExperimentalDeferredTransitionApi::class,
    androidx.compose.animation.ExperimentalSharedTransitionApi::class)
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

@Serializable data class SharedPreviewConfig(
    val permit: Boolean, val commit: Boolean, val interrupt: Boolean, val bounds: Boolean
)

@ParitySuite("shared-preview")
class SharedPreviewCases {
    // DeferredSharedElementTest also supplies this clock. Repeated constant
    // scale samples otherwise pick up wall-clock jitter in the release velocity.
    @Suppress("INVISIBLE_REFERENCE", "INVISIBLE_MEMBER")
    private inline fun withGestureClock(writer: CaptureWriter, block: (ComposeHost) -> Unit) {
        ComposeHost(writer, 160, 96).use { host ->
            val previous = testTimeSource
            try {
                testTimeSource = { host.timeUs.coerceAtLeast(0) / 1000 }
                block(host)
            } finally {
                testTimeSource = previous
            }
        }
    }

    @ParityScenario("gesture")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<SharedPreviewConfig>()
        val state = DeferredTransitionState(false)
        var slide by mutableIntStateOf(0)
        lateinit var parent: DeferredTransition<Boolean>
        val gesture = MutableContentTransform(
            initialOffsetVelocityProvider = { Offset.Zero }, targetOffsetVelocityProvider = { Offset.Zero }
        ) {
            initialContentTransform {
                scale = .5f
                transformOrigin = TransformOrigin(.25f, .5f)
                offset = IntOffset(slide * ComposeHost.RenderScale, -4 * ComposeHost.RenderScale)
                alpha = .6f
            }
            targetContentTransform { offset = IntOffset(60 * ComposeHost.RenderScale, 0) }
        }
        withGestureClock(writer) { host ->
            host.mount {
                parent = rememberDeferredTransition(state)
                SharedTransitionLayout(Modifier.fillMaxSize().background(Color.White)) {
                    parent.DeferredAnimatedContent(
                        transitionSpec = {
                            (fadeIn(tween(160, easing = LinearEasing)) togetherWith
                                fadeOut(tween(160, easing = LinearEasing))).using(null)
                        },
                        mutableTransformSpec = { gesture }
                    ) { second ->
                        val key = rememberSharedContentState("photo", SharedContentConfig(config.permit))
                        val spec = BoundsTransform { _, _ -> tween(160, easing = LinearEasing) }
                        Box(Modifier.fillMaxSize()) {
                            val endpoint = Modifier.offset(if (second) 88.dp else 8.dp, if (second) 36.dp else 8.dp)
                            val shared = if (config.bounds) endpoint.sharedBounds(
                                key, this@DeferredAnimatedContent,
                                enter = fadeIn(tween(160, easing = LinearEasing)),
                                exit = fadeOut(tween(160, easing = LinearEasing)), boundsTransform = spec
                            ) else endpoint.sharedElement(key, this@DeferredAnimatedContent, boundsTransform = spec)
                            Box(shared.size(if (second) 48.dp else 32.dp, if (second) 40.dp else 24.dp)
                                .background(if (second) Color.Blue else Color.Red))
                        }
                    }
                }
            }
            for (frame in 0..64) {
                val time = frame * 16_000L
                host.advanceTo(time)
                if (config.interrupt) when (frame) {
                    2 -> state.animateTo(true)
                    6 -> state.defer(false)
                    9 -> slide = 8
                    11 -> state.animateTo(false)
                } else when (frame) {
                    2 -> state.defer(true)
                    5 -> slide = 8
                    9 -> state.animateTo(config.commit)
                }
                host.frame(time)
                if (frame !in listOf(0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 18, 20, 21, 22, 23, 25, 30, 44, 64)) continue
                val id = "frame-$frame"
                fun describe(t: Transition<*>): String {
                    val values = t.animations.joinToString { a -> "${a.label}=${a.value}" }
                    return "${t.currentState}->${t.targetState} $values " + t.transitions.joinToString { describe(it) }
                }
                writer.record(time, "channels", describe(parent))
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("pages", "content", null, listOf(
                    flag("target", parent.targetState), flag("pending", state.pendingTargetState != null)
                )))))
            }
        }
    }
}

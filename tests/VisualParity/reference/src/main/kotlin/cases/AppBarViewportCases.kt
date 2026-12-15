@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.gestures.*
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.nestedscroll.*
import androidx.compose.ui.input.pointer.PointerEventType
import androidx.compose.ui.unit.*
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable
import kotlin.math.roundToInt

@Serializable data class AppBarTouchConfig(val linear: Boolean)
@Serializable data class AppBarViewportConfig(val mode: String, val nested: Boolean, val velocity: Double)

@ParitySuite("app-bar-viewport")
class AppBarViewportCases {
    @ParityScenario("touch") suspend fun captureTouch(writer: CaptureWriter) {
        val config = writer.readConfig<AppBarTouchConfig>()
        val scale = ComposeHost.RenderScale.toFloat()
        val top = TopAppBarState(-Float.MAX_VALUE, 0f, 0f)
        val bottom = BottomAppBarState(-Float.MAX_VALUE, -12f * scale, 0f)
        val linear = tween<Float>(160, easing = LinearEasing)
        lateinit var scroll: androidx.compose.foundation.ScrollState
        ComposeHost(writer, 320, 360).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    scroll = rememberScrollState()
                    val topBehavior = if (config.linear)
                        TopAppBarDefaults.enterAlwaysScrollBehavior(top, isScrollingContentAtStart = { scroll.value == 0 }, snapAnimationSpec = linear)
                    else TopAppBarDefaults.enterAlwaysScrollBehavior(top, isScrollingContentAtStart = { scroll.value == 0 })
                    val bottomBehavior = if (config.linear)
                        BottomAppBarDefaults.exitAlwaysScrollBehavior(bottom, snapAnimationSpec = linear)
                    else BottomAppBarDefaults.exitAlwaysScrollBehavior(bottom)
                    Scaffold(
                        modifier = Modifier.nestedScroll(topBehavior.nestedScrollConnection)
                            .nestedScroll(bottomBehavior.nestedScrollConnection),
                        contentWindowInsets = WindowInsets(0),
                        topBar = {
                            TopAppBar(title = {}, windowInsets = WindowInsets(0), scrollBehavior = topBehavior,
                                colors = TopAppBarDefaults.topAppBarColors(containerColor = Color.Blue, scrolledContainerColor = Color.Blue))
                        },
                        bottomBar = {
                            BottomAppBar(windowInsets = WindowInsets(0), scrollBehavior = bottomBehavior, containerColor = Color.Black) {}
                        }
                    ) { padding ->
                        Box(Modifier.fillMaxSize().padding(padding).consumeWindowInsets(padding).verticalScroll(scroll)) {
                            Box(Modifier.fillMaxWidth().height(800.dp).background(Color.Cyan))
                        }
                    }
                }
            }
            host.frame(-1000); host.frame(0)
            for (frame in 1..60) {
                val time = frame * 16000L
                host.advanceTo(time)
                if (frame == 1 || frame == 2 || frame == 6) {
                    val type = when (frame) {
                        1 -> PointerEventType.Press
                        2 -> PointerEventType.Move
                        else -> PointerEventType.Release
                    }
                    val point = Offset(160f, if (frame == 1) 200f else 162f)
                    host.sendTouchPx(type, point * scale)
                    host.scheduler.runCurrent()
                    writer.record(time, "input", "$type $point")
                }
                host.frame(time)
                when (frame) {
                    1, 2, 6, 7, 8, 11, 15, 16, 17, 18, 22, 27, 32, 40, 60 -> {
                        val id = "frame-$frame"
                        writer.submit(host.snapshot(id, id, listOf(ProbePoint("viewport", "viewport", null, listOf(
                            number("top", top.heightOffset.toDouble(), "px"),
                            number("bottom", bottom.heightOffset.toDouble(), "px"),
                            number("body", scroll.value.toDouble() / scale, "dip"))))))
                    }
                }
            }
        }
    }

    @ParityScenario("scroll") suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<AppBarViewportConfig>()
        val top = TopAppBarState(-Float.MAX_VALUE, 0f, 0f)
        val bottom = BottomAppBarState(-Float.MAX_VALUE, 0f, 0f)
        val dispatcher = NestedScrollDispatcher()
        val leaf = object : NestedScrollConnection {}
        lateinit var scope: CoroutineScope
        var offset by mutableFloatStateOf(0f)
        var used = Offset.Zero
        var velocity = Velocity.Zero
        ComposeHost(writer, 320, 300).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    scope = rememberCoroutineScope()
                    val topBehavior = when (c.mode) {
                        "pinned" -> TopAppBarDefaults.pinnedScrollBehavior(top)
                        "enter" -> TopAppBarDefaults.enterAlwaysScrollBehavior(top, isScrollingContentAtStart = { false })
                        else -> TopAppBarDefaults.exitUntilCollapsedScrollBehavior(top)
                    }
                    val bottomBehavior = BottomAppBarDefaults.exitAlwaysScrollBehavior(bottom)
                    val topConnection = Modifier.nestedScroll(topBehavior.nestedScrollConnection)
                    val bottomConnection = Modifier.nestedScroll(bottomBehavior.nestedScrollConnection)
                    Box(Modifier.fillMaxSize().then(if (c.nested) topConnection else Modifier)) {
                        Column(Modifier.fillMaxSize().background(Color.White)
                            .then(if (c.nested) Modifier else topConnection).then(bottomConnection).nestedScroll(leaf, dispatcher)) {
                            TopAppBar(title = {}, windowInsets = WindowInsets(0), scrollBehavior = topBehavior)
                            Box(Modifier.weight(1f).fillMaxWidth().clipToBounds().background(Color.White)) {
                                Box(Modifier.offset { IntOffset(0, ((80f-offset)*density).roundToInt()) }
                                    .height(6.dp).fillMaxWidth().background(Color(0xFF000080)))
                            }
                            BottomAppBar(windowInsets = WindowInsets(0), scrollBehavior = bottomBehavior) {}
                        }
                    }
                }
            }
            host.frame(0)
            fun sample(id: String) = writer.submit(host.snapshot(id, id, listOf(ProbePoint("viewport", "viewport", null, listOf(
                number("top", top.heightOffset.toDouble(), "px"), number("top-content", top.contentOffset.toDouble(), "px"),
                number("bottom", bottom.heightOffset.toDouble(), "px"), number("bottom-content", bottom.contentOffset.toDouble(), "px"),
                number("body", offset.toDouble(), "dip"), number("used-x", used.x.toDouble(), "px"),
                number("used-y", used.y.toDouble(), "px"), number("fling-y", velocity.y.toDouble(), "px/s"))))))
            sample("initial")
            for (i in 1..90) {
                val time = i * 16000L
                host.advanceTo(time)
                if (i <= 4) {
                    val y = when (i) { 1 -> -24; 2 -> -96; 3 -> -31; else -> 18 }
                    val input = Offset(8f, y * ComposeHost.RenderScale.toFloat())
                    val pre = dispatcher.dispatchPreScroll(input, NestedScrollSource.UserInput)
                    val remaining = input - pre
                    val target = (offset - remaining.y / ComposeHost.RenderScale).coerceIn(0f, 72f)
                    val body = Offset(remaining.x * .5f, (offset - target) * ComposeHost.RenderScale)
                    offset = target
                    used = pre + body + dispatcher.dispatchPostScroll(body, remaining - body, NestedScrollSource.UserInput)
                }
                if (i == 5) scope.launch {
                    val input = Velocity(0f, c.velocity.toFloat() * ComposeHost.RenderScale)
                    val pre = dispatcher.dispatchPreFling(input)
                    velocity = pre + dispatcher.dispatchPostFling(Velocity.Zero, input - pre)
                }
                host.frame(time)
                if (i in listOf(1,2,3,4,5,6,8,12,20,40,90)) sample("frame-$i")
            }
        }
    }
}

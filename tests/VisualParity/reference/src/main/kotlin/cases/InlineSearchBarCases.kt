@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
@file:Suppress("DEPRECATION")
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CutCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.navigationevent.NavigationEvent
import androidx.compose.ui.platform.PlatformContext
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class InlineSearchBarConfig(val initial: Boolean, val reverse: Boolean = false,
    val cut: Boolean = false, val rtl: Boolean = false, val insets: Boolean = false,
    val back: String? = null, val left: Boolean = true)

@ParitySuite("inline-search-bar")
class InlineSearchBarCases {
    @ParityScenario("presentation")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<InlineSearchBarConfig>()
        val context = PlatformContext.Empty()
        ComposeHost(writer, 320, 224, context).use { host ->
            val bar = Probe()
            val input = Probe()
            val results = Probe()
            var expanded by mutableStateOf(config.initial)
            var requested = false
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme()) {
                    Box(Modifier.fillMaxSize().background(Color.White)
                        .consumeWindowInsets(PaddingValues(top = if (config.insets) 7.dp else 0.dp))) {
                        CompositionLocalProvider(LocalLayoutDirection provides if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            SearchBar(inputField = {
                                Box(input.modifier().defaultMinSize(minWidth = 120.dp).height(40.dp), contentAlignment = Alignment.CenterStart) {
                                    Box(Modifier.padding(horizontal = 9.dp).size(16.dp, 12.dp).background(Color.Magenta))
                                }
                            }, expanded = expanded, onExpandedChange = { requested = true; if (config.back != "hold") expanded = it }, modifier = bar.modifier(),
                                windowInsets = if (config.insets) WindowInsets(6.dp, 20.dp, 4.dp, 10.dp) else WindowInsets(0),
                                shape = if (config.cut) CutCornerShape(10.dp) else SearchBarDefaults.inputFieldShape) {
                                Box(results.modifier().fillMaxWidth().height(58.dp).background(Color.Blue))
                            }
                        }
                    }
                }
            }
            host.frame(0)
            fun sample(t: Long) {
                val present = results.coordinates?.isAttached == true
                val points = mutableListOf(ProbePoint("bar", "inline-search", null, bar.geometry()),
                    ProbePoint("input", "input-slot", "bar", input.geometry()),
                    ProbePoint("state", "search", null, listOf(flag("present", present, definition = "inline-search.results.present"))))
                if (config.back != null) points.add(ProbePoint("gesture", "back", null,
                    listOf(flag("requested", requested), flag("expanded", expanded))))
                if (present) points.add(ProbePoint("results", "results-slot", "bar", results.geometry()))
                writer.submit(host.snapshot("frame-$t", "frame-$t", points))
            }
            sample(0)
            if (config.back != null) {
                val dispatcher = context.architectureComponentsOwner.navigationEventDispatcherOwner.navigationEventDispatcher
                val gesture = BackGestureInput(if (config.left) NavigationEvent.EDGE_LEFT else NavigationEvent.EDGE_RIGHT)
                dispatcher.addInput(gesture)
                val scale = ComposeHost.RenderScale.toFloat()
                try {
                    for (t in 16000L..512000L step 16000L) {
                        host.advanceTo(t)
                        when (t) {
                            16000L -> gesture.start(50 * scale)
                            32000L -> gesture.move(.25f, 50 * scale)
                            48000L -> gesture.move(.8f, 202 * scale)
                            64000L -> gesture.move(.8f, -75 * scale)
                            80000L -> if (config.back == "cancel") gesture.cancel() else gesture.finish()
                        }
                        host.frame(t)
                        if (t in listOf(16000L, 32000L, 48000L, 64000L, 80000L, 96000L, 128000L, 192000L, 384000L, 512000L))
                            sample(t)
                    }
                } finally { dispatcher.removeInput(gesture) }
                return
            }
            for (t in 16000L..1792000L step 16000L) {
                host.advanceTo(t)
                if (t == 16000L) expanded = !config.initial
                if (config.reverse && t in listOf(240000L, 336000L)) expanded = t == 336000L
                if (t == 1056000L) expanded = config.initial
                host.frame(t)
                if (t in listOf(96000L, 144000L, 224000L, 288000L, 400000L, 592000L, 1024000L, 1200000L, 1376000L, 1792000L))
                    sample(t)
            }
        }
    }
}

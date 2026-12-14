@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.scrollBy
import androidx.compose.foundation.layout.*
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.carousel.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.RectangleShape
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.*
import kotlinx.serialization.Serializable

@Serializable data class CarouselFirstLayoutConfig(val action: String, val variant: String = "Uncontained", val count: Int = 12)

@ParitySuite("carousel-first-layout")
class CarouselFirstLayoutCases {
    @ParityScenario("place") suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<CarouselFirstLayoutConfig>()
        val state = CarouselState { c.count }
        var show by mutableStateOf(false)
        lateinit var scope: CoroutineScope
        val colors = listOf(Color(0xFF6495ED), Color(0xFFFF7F50), Color(0xFF8FBC8F))
        ComposeHost(writer, 320, 140).use { host ->
            host.mount {
                scope = rememberCoroutineScope()
                MaterialTheme {
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        if (show) {
                            val modifier = Modifier.size(320.dp, 120.dp)
                            val content: @Composable CarouselItemScope.(Int) -> Unit = { index ->
                                Box(Modifier.fillMaxSize().maskClip(RectangleShape).background(colors[index % colors.size]))
                            }
                            when (c.variant) {
                                "MultiBrowse" -> HorizontalMultiBrowseCarousel(state, 128.dp, modifier,
                                    itemSpacing = 8.dp, userScrollEnabled = false, content = content)
                                "CenteredHero" -> HorizontalCenteredHeroCarousel(state, modifier, preferredItemWidth = 128.dp,
                                    itemSpacing = 8.dp, userScrollEnabled = false, content = content)
                                else -> HorizontalUncontainedCarousel(state, 128.dp, modifier,
                                    itemSpacing = 8.dp, userScrollEnabled = false, content = content)
                            }
                        }
                    }
                }
            }
            host.frame(0)
            var used = 0f
            val request = scope.launch(start = CoroutineStart.UNDISPATCHED) {
                when (c.action) {
                    "distance" -> used = state.scrollBy(52f * ComposeHost.RenderScale) / ComposeHost.RenderScale
                    "animate" -> state.animateScrollToItem(6)
                    else -> state.scrollToItem(6)
                }
            }
            fun sample(id: String) = writer.submit(host.snapshot(id, id, listOf(ProbePoint("pager", "pager", null, listOf(
                number("item", state.currentItem.toDouble(), "index"), number("used", used.toDouble(), "dip"),
                flag("completed", request.isCompleted), flag("cancelled", request.isCancelled),
                flag("scrolling", state.isScrollInProgress))))))
            sample("requested")
            for (i in 1..90) {
                val time = i * 16000L
                host.advanceTo(time)
                if (i == 1 && c.action == "cancel") request.cancel()
                if (i == 2) show = true
                host.frame(time)
                host.scheduler.runCurrent()
                host.draw()
                if (i in listOf(1,2,3,4,8,16,32,64,90)) sample("frame-$i")
            }
        }
    }
}

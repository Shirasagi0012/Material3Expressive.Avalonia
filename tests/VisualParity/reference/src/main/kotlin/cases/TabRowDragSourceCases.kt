@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.background
import androidx.compose.foundation.interaction.DragInteraction
import androidx.compose.foundation.interaction.Interaction
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.PointerEventType
import androidx.compose.ui.input.pointer.PointerType
import androidx.compose.ui.platform.PlatformContext
import androidx.compose.ui.platform.ViewConfiguration

@ParitySuite("tab-row-drag-source")
class TabRowDragSourceCases {
    @ParityScenario("gesture")
    suspend fun gesture(writer: CaptureWriter) {
        val c = writer.readConfig<TabRowConfig>()
        val empty = PlatformContext.Empty()
        val desktop = object : PlatformContext by empty {
            override val viewConfiguration = object : ViewConfiguration by empty.viewConfiguration {
                override val touchSlop = 18f * ComposeHost.RenderScale
            }
        }
        ComposeHost(writer,384,180,desktop).use { host ->
            val scene = TabRowCases.TabScene(c)
            val state = ScrollState(0)
            scene.externalScrollState = state
            val events = mutableListOf<Interaction>()
            var mounted by mutableStateOf(true)
            host.mount {
                LaunchedEffect(state) { state.interactionSource.interactions.collect { events += it } }
                Box(Modifier.fillMaxSize().background(Color.White)) { if(mounted) scene.Content() }
            }
            host.frame(0)
            fun sample(id: String) {
                val starts = events.filterIsInstance<DragInteraction.Start>()
                val stops = events.filterIsInstance<DragInteraction.Stop>()
                val cancels = events.filterIsInstance<DragInteraction.Cancel>()
                writer.submit(host.snapshot(id,id,listOf(ProbePoint("scroll","tab-strip",null,listOf(
                    number("starts",starts.size.toDouble(),"count"),number("stops",stops.size.toDouble(),"count"),
                    number("cancels",cancels.size.toDouble(),"count"),number("value",state.value.toDouble(),"px"),
                    flag("paired",stops.all { it.start in starts } && cancels.all { it.start in starts }))))
                ))
            }
            sample("initial")
            fun touch(time: Long, id: String, type: PointerEventType, distance: Float) {
                host.advanceTo(time)
                val point = Offset(170f + (if(c.rtl) distance else -distance),40f) * ComposeHost.RenderScale.toFloat()
                if(id == "end" && c.action == "cancel") host.scene.cancelPointerInput()
                else host.scene.sendPointerEvent(type,point,timeMillis=1000+time/1000,type=PointerType.Touch)
                writer.record(time,"input",id)
                host.frame(time); sample(id)
            }
            touch(16000,"down",PointerEventType.Press,0f)
            touch(32000,"drag",PointerEventType.Move,40f)
            touch(48000,"moving",PointerEventType.Move,65f)
            if(c.action=="detach") {
                host.advanceTo(64000); mounted=false; writer.record(64000,"mutation","detach")
                host.frame(64000); sample("detach")
            } else touch(320000,"end",PointerEventType.Release,65f)
        }
    }
}

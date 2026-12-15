@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.nestedscroll.*
import androidx.compose.ui.input.pointer.PointerEventType
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.coroutines.*
import kotlinx.serialization.Serializable

@Serializable data class SearchAppBarScrollConfig(val action:String,val rtl:Boolean=false,val reverse:Boolean=false,val stretch:Boolean=false)

@ParitySuite("search-app-bar-scroll")
class SearchAppBarScrollCases {
    @ParityScenario("scroll") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<SearchAppBarScrollConfig>()
        var generation by mutableIntStateOf(0)
        var enabled by mutableStateOf(true)
        lateinit var behavior:SearchBarScrollBehavior
        lateinit var scroll:ScrollState
        lateinit var scope:CoroutineScope
        val dispatcher=NestedScrollDispatcher()
        val childConnection=object:NestedScrollConnection{}
        val bar=Probe();val viewport=Probe()
        ComposeHost(writer,400,300).use { host ->
            host.mount {
                MaterialTheme(colorScheme=lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                    CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl)LayoutDirection.Rtl else LayoutDirection.Ltr) {
                        scope=rememberCoroutineScope()
                        scroll=rememberScrollState()
                        val scrollState=remember(generation){SearchBarScrollState(-Float.MAX_VALUE,0f,0f)}
                        behavior = if (c.action == "touch-tween") {
                            SearchBarDefaults.enterAlwaysSearchBarScrollBehavior(
                                scrollState = scrollState, snapAnimationSpec = tween(160, easing = LinearEasing))
                        } else {
                            SearchBarDefaults.enterAlwaysSearchBarScrollBehavior(
                                scrollState = scrollState, canScroll = { enabled }, reverseLayout = c.reverse)
                        }
                        Scaffold(modifier=Modifier.nestedScroll(behavior.nestedScrollConnection),contentWindowInsets=WindowInsets(0),
                            topBar={AppBarWithSearch(state=rememberSearchBarState(),modifier=bar.modifier(),scrollBehavior=behavior,
                                windowInsets=WindowInsets(0),inputField={Box((if(c.stretch)Modifier.fillMaxWidth()else Modifier.width(240.dp)).height(56.dp).background(Color.Magenta))})}) { padding ->
                            Box(Modifier.fillMaxSize().padding(padding).consumeWindowInsets(padding)) {
                                Column(viewport.modifier().fillMaxSize().nestedScroll(childConnection,dispatcher).verticalScroll(scroll)) {
                                    repeat(20){i->Box(Modifier.fillMaxWidth().height(40.dp).background(if(i%2==0)Color.Cyan else Color.Yellow))}
                                }
                            }
                        }
                    }
                }
            };host.frame(-1000);host.frame(0)
            fun sample(id:String) { val state=behavior.scrollState
                writer.submit(host.snapshot(id,id,listOf(
                    ProbePoint("bar","search-app-bar",null,bar.geometry()),
                    ProbePoint("viewport","scroll-viewport",null,viewport.geometry()),
                    ProbePoint("scroll","scroll-state",null,listOf(number("offset",(state.scrollOffset/ComposeHost.RenderScale).toDouble(),"dip"),
                        number("limit",(state.scrollOffsetLimit/ComposeHost.RenderScale).toDouble(),"dip"),
                        number("content",(state.contentOffset/ComposeHost.RenderScale).toDouble(),"dip"),number("body",scroll.value.toDouble()/ComposeHost.RenderScale,"dip"))))))
            }
            val frameGrid = FrameGrid(host)
            fun change(time:Long,id:String,change:()->Unit){frameGrid.advanceTo(time);change();writer.record(time,"scroll",id);host.scheduler.runCurrent();host.draw();sample(id)}
            fun at(vararg times:Long){times.forEach{frameGrid.advanceTo(it);host.draw();sample("time-$it")}}
            fun delta(value:Float){
                val available=Offset(0f,-value*ComposeHost.RenderScale)
                val pre=dispatcher.dispatchPreScroll(available,NestedScrollSource.UserInput)
                val afterPre=available-pre
                val used=Offset(0f,-scroll.dispatchRawDelta(-afterPre.y))
                dispatcher.dispatchPostScroll(used,afterPre-used,NestedScrollSource.UserInput)
            }
            sample("initial")
            if (c.action == "fling" || c.action == "touch-snap" || c.action == "touch-tween") {
                val snap = c.action != "fling"
                val scale = ComposeHost.RenderScale.toFloat()
                for (frame in 1..64) {
                    val time = frame * 16000L
                    host.advanceTo(time)
                    if (frame <= 2 || frame == 10 || !snap && (frame <= 4 || frame == 6 || frame == 8)) {
                        val type = when (frame) {
                            1 -> PointerEventType.Press
                            10 -> PointerEventType.Release
                            else -> PointerEventType.Move
                        }
                        val distance = if (snap) (if (frame == 1) 0f else 38f) else (minOf(frame, 8) - 1) * 24f
                        val point = Offset(200f, 250f - distance)
                        host.sendTouchPx(type, point * scale)
                        host.scheduler.runCurrent()
                        writer.record(time, "input", "$type $point")
                    }
                    host.frame(time)
                    if (frame <= 16 || frame % 4 == 0) sample("time-$time")
                }
                return
            }
            change(1000,"up-20"){delta(20f)};at(16000)
            if(c.action=="snap"){
                change(17000,"settle"){scope.launch {behavior.nestedScrollConnection.onPostFling(Velocity.Zero,Velocity.Zero)}}
                at(32000,48000,64000,96000,160000,320000,640000);return
            }
            if(c.action=="disable")change(17000,"disable"){enabled=false}
            if(c.action=="replace")change(17000,"replace"){generation++}
            change(33000,"cross-limit"){delta(100f)};at(48000)
            change(65000,"body-scroll"){delta(40f)};at(80000)
            change(97000,"down-12"){delta(-12f)};at(112000)
            change(129000,"down-to-start"){delta(-180f)};at(144000,320000)
        }
    }
}

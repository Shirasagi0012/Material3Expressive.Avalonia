@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ProvidedValue
import androidx.navigationevent.*
import androidx.compose.material3.DrawerValue
import kotlinx.coroutines.launch

@ParitySuite("navigation-drawer-back")
class NavigationDrawerBackCases {
    private class Input(private val edge:Int):NavigationEventInput() {
        fun start()=dispatchOnBackStarted(NavigationEvent(swipeEdge=edge,progress=0f))
        fun move(value:Float)=dispatchOnBackProgressed(NavigationEvent(swipeEdge=edge,progress=value))
        fun cancel()=dispatchOnBackCancelled()
        fun finish()=dispatchOnBackCompleted()
    }
    @ParityScenario("progress") suspend fun progress(writer:CaptureWriter) {
        val c=writer.readConfig<NavigationDrawerConfig>()
        val dispatcher=NavigationEventDispatcher()
        val owner=object:NavigationEventDispatcherOwner { override val navigationEventDispatcher=dispatcher }
        val input=Input(if(c.action=="left")NavigationEvent.EDGE_LEFT else NavigationEvent.EDGE_RIGHT)
        dispatcher.addInput(input)
        // navigationevent-compose is a runtime dependency of the pinned ui-backhandler.
        // Supply its actual public composition local without changing the fixture's dependency locks.
        val ownerLocal=Class.forName("androidx.navigationevent.compose.LocalNavigationEventDispatcherOwner")
        val provided=ownerLocal.getMethod("provides",NavigationEventDispatcherOwner::class.java)
            .invoke(ownerLocal.getField("INSTANCE").get(null),owner) as ProvidedValue<*>
        ComposeHost(writer,c.hostWidth,320,NavigationDrawerCases.desktopContext(c.hostWidth)).use { host ->
            val scene=NavigationDrawerCases.Scene(c)
            host.mount { CompositionLocalProvider(provided) { scene.Content() } }
            host.frame(-1000);host.frame(0)
            fun sample(id:String)=writer.submit(host.snapshot(id,id,scene.measure()))
            fun change(time:Long,id:String,action:()->Unit) {
                host.advanceTo(time);action();writer.record(time,"back",id);host.scheduler.runCurrent()
                host.draw();host.frame(time);sample(id)
            }
            sample("initial")
            change(16000,"begin"){input.start()}
            change(32000,"quarter"){input.move(.25f)}
            change(48000,"full"){input.move(1f)}
            change(64000,"cancel"){input.cancel()}
            for(time in 80000L..656000L step 16000L) host.frame(time)
            sample("cancel-settled")
            change(672000,"reopen"){scene.scope.launch { scene.state.snapTo(DrawerValue.Open) }}
            change(688000,"restart"){input.start()}
            change(704000,"half"){input.move(.5f)}
            change(720000,"complete"){input.finish()}
            for(time in 736000L..1248000L step 16000L) {
                host.frame(time)
                if(time in listOf(752000L,816000L,1248000L)) sample("closing-$time")
            }
        }
    }
}

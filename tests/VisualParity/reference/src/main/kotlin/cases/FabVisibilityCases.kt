@file:OptIn(androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.animation.core.spring
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class FabVisibilityConfig(val rtl:Boolean, val action:String)

@ParitySuite("fab-visibility")
class FabVisibilityCases {
    @ParityScenario("visibility")
    suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<FabVisibilityConfig>()
        ComposeHost(writer,160,120).use { host ->
            val probe=Probe()
            var visible by mutableStateOf(c.action!="show")
            var retarget by mutableStateOf(false)
            host.mount {
                MaterialTheme(motionScheme=MotionScheme.expressive()) {
                    CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                        Box(Modifier.fillMaxSize().background(Color.White),contentAlignment=Alignment.Center) {
                            Box(probe.modifier()) {
                              Box(Modifier.animateFloatingActionButton(visible,
                                if(retarget) Alignment.BottomEnd else Alignment.CenterStart, .35f,
                                alphaAnimationSpec=if(retarget) spring(1f,140f) else null)
                                .size(71.dp,43.dp).background(Color(0xff000080)),contentAlignment=Alignment.Center) {
                                Box(Modifier.size(35.dp,17.dp).background(Color(0xffffd700)))
                              }
                            }
                        }
                    }
                }
            }
            host.frame(-1000);host.frame(0)
            fun sample(id:String)=writer.submit(host.snapshot(id,id,listOf(ProbePoint("wrapper","fab-visibility",null,
                probe.geometry().filter { it.name=="box" || it.name=="size" }))))
            sample("initial")
            for(time in 0L..800000L step 16000L) {
                host.frame(time)
                if(time==0L || time==64000L && c.action in listOf("reverse","retarget")) {
                    if(time==64000L && c.action=="retarget") retarget=true else visible=!visible
                    writer.record(time,"mutation",if(time==0L)"toggle" else c.action)
                    host.draw();host.frame(time)
                }
                if(time in listOf(16000L,32000L,64000L,80000L,112000L,160000L,320000L,800000L)) sample("time-$time")
            }
        }
    }
}

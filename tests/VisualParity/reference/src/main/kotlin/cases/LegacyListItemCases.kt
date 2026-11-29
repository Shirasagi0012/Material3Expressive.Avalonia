@file:Suppress("DEPRECATION")
@file:OptIn(androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.*
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class LegacyListItemConfig(val kind:String,val rtl:Boolean)

@ParitySuite("legacy-list-item")
class LegacyListItemCases {
    @ParityScenario("row")
    suspend fun row(writer:CaptureWriter) {
        val c=writer.readConfig<LegacyListItemConfig>()
        ComposeHost(writer,320,180).use { host ->
            val rowProbe=Probe()
            val slots=mutableMapOf<String,Probe>()
            var stage by mutableIntStateOf(0)
            @Composable fun slot(name:String,w:Int,h:Int) {
                val probe=slots.getOrPut(name){Probe()}
                val baselines=if(name=="supporting" && c.kind=="baselines") Modifier.layout { m,constraints ->
                    val p=m.measure(constraints)
                    layout(p.width,p.height,mapOf(FirstBaseline to 9.dp.roundToPx(),LastBaseline to 27.dp.roundToPx())) { p.place(0,0) }
                } else Modifier
                Box(probe.modifier().then(baselines).size(w.dp,h.dp).background(LocalContentColor.current))
            }
            host.mount {
                MaterialTheme(colorScheme=if(c.kind=="tonal") darkColorScheme() else lightColorScheme()) {
                    CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                        Box(Modifier.fillMaxSize().background(Color.White),contentAlignment=Alignment.Center) {
                            val constraint=when(c.kind) {
                                "unbounded" -> Modifier.wrapContentWidth(unbounded=true)
                                "constrained" -> Modifier.size(113.dp,51.dp)
                                else -> Modifier.width(260.dp)
                            }
                            ListItem(headlineContent={slot("headline",54,19)}, modifier=constraint.then(rowProbe.modifier()),
                                leadingContent=if(stage!=2) {{slot("leading",25,if(c.kind=="tall")96 else 25)}} else null,
                                trailingContent={slot("trailing",17,13)},
                                overlineContent=if(c.kind in listOf("three","overline","constrained") || stage==1) {{slot("overline",38,17)}} else null,
                                supportingContent=if(c.kind in listOf("three","supporting","baselines","constrained") || stage>0)
                                    {{slot("supporting",61,if(c.kind=="baselines")34 else 21)}} else null,
                                tonalElevation=if(c.kind=="tonal")3.dp else 0.dp,shadowElevation=if(c.kind=="tonal")2.dp else 0.dp)
                        }
                    }
                }
            }
            host.frame(-1000);host.frame(0)
            fun point(id:String,p:Probe)=ProbePoint(id,if(id=="row")"legacy-list-item" else "content",
                if(id=="row")null else "row",p.geometry().filter {it.name=="box" || it.name=="size"})
            fun sample(id:String)=writer.submit(host.snapshot(id,id,listOf(point("row",rowProbe))+slots.map{point(it.key,it.value)}))
            sample("initial")
            if(c.kind=="slots") {
                stage=1;host.frame(16000);sample("three")
                stage=2;host.frame(32000);slots.remove("overline");slots.remove("leading");sample("two")
            }
        }
    }
}

@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable
data class AppBarWeightConfig(val variant: String, val rtl: Boolean, val width: Double, val spacing: Double)

@ParitySuite("appbar-weight")
class AppBarWeightCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<AppBarWeightConfig>()
        ComposeHost(writer, 320, 160).use { host ->
            var step by mutableIntStateOf(0)
            val probes = listOf("bar", "first", "first-content", "fixed", "second", "second-content").associateWith { Probe() }
            host.mount {
                MaterialTheme {
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            val modifier = probes.getValue("bar").modifier().width(c.width.dp)
                            val actions: @Composable RowScope.() -> Unit = {
                                val weight = if (step == 2) Modifier else Modifier.weight(1f, fill = step == 0)
                                Box(probes.getValue("first").modifier().then(weight).align(Alignment.Top)) {
                                    Box(probes.getValue("first-content").modifier().size(7.dp, 9.dp).background(Color.Red))
                                }
                                Box(probes.getValue("fixed").modifier().size(17.dp, 30.dp).background(Color(0xff008000)))
                                Box(probes.getValue("second").modifier().weight(if (step == 2) 1f else 2f)
                                    .align(if (step == 2) Alignment.Top else Alignment.Bottom)) {
                                    Box(probes.getValue("second-content").modifier().size(13.dp, 12.dp).background(Color.Blue))
                                }
                            }
                            when (c.variant) {
                                "top" -> TopAppBar(title = {}, modifier = modifier, actions = actions, contentPadding = PaddingValues(0.dp),
                                    colors = TopAppBarDefaults.topAppBarColors(containerColor = Color.White))
                                "bottom" -> BottomAppBar(actions = actions, modifier = modifier, containerColor = Color.White,
                                    contentPadding = PaddingValues(0.dp), floatingActionButton = { Box(Modifier.size(16.dp, 20.dp).background(Color.Black)) })
                                else -> FlexibleBottomAppBar(modifier = modifier, containerColor = Color.White, contentPadding = PaddingValues(0.dp),
                                    horizontalArrangement = Arrangement.spacedBy(c.spacing.dp), content = actions)
                            }
                        }
                    }
                }
            }
            fun sample(id: String) = writer.submit(host.snapshot(id, id, probes.map { (name, probe) ->
                ProbePoint(name, name, null, probe.geometry().filter { it.name == "box" || it.name == "size" })
            }))
            host.frame(0)
            sample("filled")
            step = 1
            host.frame(16000)
            sample("unfilled")
            step = 2
            host.frame(32000)
            sample("unweighted-first")
        }
    }
}

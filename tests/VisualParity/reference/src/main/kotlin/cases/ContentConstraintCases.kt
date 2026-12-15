@file:OptIn(androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.RectangleShape
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable
data class ContentConstraintConfig(val owner: String, val rtl: Boolean)

@ParitySuite("content-constraint")
class ContentConstraintCases {
    @ParityScenario("dynamic")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<ContentConstraintConfig>()
        ComposeHost(writer, 320, 240).use { host ->
            val outer = Probe()
            val child = Probe()
            var step by mutableIntStateOf(0)
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    val direction = if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr
                    CompositionLocalProvider(LocalLayoutDirection provides direction) {
                        Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                            val bounds = when (step) {
                                0 -> Modifier.size(120.dp, 64.dp)
                                1 -> Modifier.size(200.dp, 96.dp)
                                2 -> Modifier.size(28.dp, 20.dp)
                                3 -> Modifier.sizeIn(minWidth = 72.dp, minHeight = 52.dp)
                                else -> Modifier
                            }
                            val content: @Composable () -> Unit = {
                                Box(child.modifier().size(32.dp, 24.dp).background(Color.Blue))
                            }
                            val modifier = outer.modifier().then(bounds)
                            when (config.owner) {
                                "surface" -> Surface(modifier, RectangleShape, Color.White, content = content)
                                "clickable" -> Surface(onClick = {}, modifier = modifier, shape = RectangleShape,
                                    color = Color.White, content = content)
                                "card" -> Card(modifier = modifier, shape = RectangleShape,
                                    colors = CardDefaults.cardColors(containerColor = Color.White)) { content() }
                                else -> error("Unexpected owner")
                            }
                        }
                    }
                }
            }
            host.frame(-1000)
            fun geometry(id: String, probe: Probe) =
                ProbePoint(id, id, null, probe.geometry().filter { it.name == "box" || it.name == "size" })
            listOf("fixed", "expand", "shrink", "minimum", "loose").forEachIndexed { i, id ->
                if (i > 0) host.advanceTo(i * 16000L - 1000)
                step = i
                host.frame(i * 16000L)
                writer.submit(host.snapshot(id, id, listOf(geometry("owner", outer), geometry("child", child))))
            }
        }
    }
}

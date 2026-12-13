@file:OptIn(androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CutCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.unit.dp
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class ButtonGroupIndicatorConfig(val enabled: Boolean, val customized: Boolean, val culture: String, val font: String = "Roboto",
    // Skiko already leaves the paragraph language unset for both variants.
    val unlocalizedFallbackFor: String? = null)

@ParitySuite("button-group-indicator")
class ButtonGroupIndicatorCases {
    @ParityScenario("interaction")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<ButtonGroupIndicatorConfig>()
        val previous = Locale.getDefault()
        Locale.setDefault(Locale.forLanguageTag(config.culture))
        try {
            ComposeHost(writer, 200, 144).use { host ->
                val state = ButtonGroupMenuState()
                val probe = Probe()
                host.mount {
                    MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive(),
                        typography = Typography(fontFamily = remember { CaseDefaults.font(writer) })) {
                        Box(Modifier.fillMaxSize().background(Color.White)) {
                            Box(Modifier.absoluteOffset(76.dp, 60.dp)) {
                                if (config.customized)
                                    ButtonGroupDefaults.OverflowIndicator(state, probe.modifier(), config.enabled,
                                        shape = CutCornerShape(topStart = 12.dp, bottomEnd = 6.dp),
                                        colors = IconButtonDefaults.filledIconButtonColors(
                                            containerColor = Color(0xFF000080), contentColor = Color.Yellow,
                                            disabledContainerColor = Color(0xFF800000), disabledContentColor = Color.Cyan))
                                else ButtonGroupDefaults.OverflowIndicator(state, probe.modifier(), config.enabled)
                            }
                        }
                    }
                }
                host.frame(0)
                val center = Offset(100f, 84f)
                for (time in 16000L..1280000L step 16000L) {
                    host.advanceTo(time)
                    when (time) {
                        32000L -> host.input("move", center)
                        400000L, 896000L -> host.input("down", center)
                        480000L, 912000L -> host.input("up", center)
                        496000L, 928000L -> host.input("move", Offset(4f, 4f))
                    }
                    host.frame(time)
                    if (time in listOf(16000L, 320000L, 464000L, 512000L, 864000L, 1280000L))
                        writer.submit(host.snapshot("frame-$time", "frame-$time", listOf(
                            ProbePoint("indicator", "button", null, probe.geometry().filter { it.name == "box" || it.name == "size" } +
                                text("name", semanticsUnder(probe.coordinates).flatMap {
                                    it.getOrNull(SemanticsProperties.ContentDescription).orEmpty()
                                }.single()) +
                                flag("showing", state.isShowing, definition = "button-group.menu.showing")))))
                }
            }
        } finally { Locale.setDefault(previous) }
    }
}

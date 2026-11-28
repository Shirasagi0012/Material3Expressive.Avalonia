@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CutCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.*
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class SheetDragHandleConfig(val constraint: String = "natural", val rtl: Boolean = false, val culture: String = "en-US")

@ParitySuite("sheet-drag-handle")
class SheetDragHandleCases {
    @ParityScenario("grip")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<SheetDragHandleConfig>()
        val previous = Locale.getDefault()
        Locale.setDefault(Locale.forLanguageTag(config.culture))
        try {
            ComposeHost(writer, 120, 100).use { host ->
                val probe = Probe()
                var customized by mutableStateOf(false)
                host.mount {
                    MaterialTheme(colorScheme = lightColorScheme()) {
                        Box(Modifier.fillMaxSize().background(Color.White)) {
                            Box(Modifier.absoluteOffset(16.dp, 12.dp)) {
                                CompositionLocalProvider(LocalLayoutDirection provides if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                                    val modifier = when (config.constraint) {
                                        "large" -> probe.modifier().size(80.dp, 64.dp)
                                        "small" -> probe.modifier().size(18.dp, 30.dp)
                                        else -> probe.modifier()
                                    }
                                    if (customized) BottomSheetDefaults.DragHandle(modifier, width = 52.25.dp, height = 12.5.dp,
                                        shape = CutCornerShape(topStart = 8.dp, bottomEnd = 4.dp), color = Color(0x993E468A))
                                    else BottomSheetDefaults.DragHandle(modifier)
                                }
                            }
                        }
                    }
                }
                fun sample(id: String) {
                    val node = checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode"))
                    val semantics = field(node, "_semanticsConfiguration") as SemanticsConfiguration
                    val description = semantics[SemanticsProperties.ContentDescription].single()
                    writer.submit(host.snapshot(id, id, listOf(ProbePoint("handle", "grip", null,
                        probe.geometry().filter { it.name == "box" || it.name == "size" } +
                            text("description", description, definition = "sheet.handle.description")))))
                }
                host.frame(0)
                sample("default")
                customized = true
                host.frame(16000)
                sample("custom")
                customized = false
                host.frame(32000)
                sample("restored")
            }
        } finally { Locale.setDefault(previous) }
    }
}

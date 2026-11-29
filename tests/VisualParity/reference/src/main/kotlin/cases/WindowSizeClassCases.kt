@file:OptIn(androidx.compose.material3.windowsizeclass.ExperimentalMaterial3WindowSizeClassApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.windowsizeclass.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.*

@kotlinx.serialization.Serializable
data class WindowSizeClassConfig(val subset: Boolean)

@ParitySuite("window-size-class")
class WindowSizeClassCases {
    @ParityScenario("sizes")
    suspend fun capture(writer: CaptureWriter) {
        val subset = writer.readConfig<WindowSizeClassConfig>().subset
        ComposeHost(writer, 96, 48).use { host ->
            host.mount { Box(Modifier.fillMaxSize().background(Color.White)) }
            val widths = if (subset) setOf(WindowWidthSizeClass.Compact, WindowWidthSizeClass.Expanded) else WindowWidthSizeClass.DefaultSizeClasses
            val heights = if (subset) setOf(WindowHeightSizeClass.Medium, WindowHeightSizeClass.Expanded) else WindowHeightSizeClass.DefaultSizeClasses
            val sizes = listOf(DpSize.Zero, DpSize(599.75.dp, 479.75.dp), DpSize(600.dp, 480.dp), DpSize(839.75.dp, 899.75.dp),
                DpSize(840.dp, 900.dp), DpSize(1200.dp, 300.dp))
            sizes.forEachIndexed { i, size ->
                host.frame(i * 16000L)
                val value = WindowSizeClass.calculateFromSize(size, widths, heights)
                writer.submit(host.snapshot("size-$i", "size-$i", listOf(ProbePoint("window", "size-class", null,
                    listOf(text("width", value.widthSizeClass.toString().substringAfterLast('.')),
                        text("height", value.heightSizeClass.toString().substringAfterLast('.')))))))
            }
        }
    }
}

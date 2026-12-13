@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.pointer.PointerEventType
import kotlinx.serialization.Serializable

@Serializable
data class PagerPanConfig(val deltas: List<Float>, val field: ScrollFieldConfig? = null, val carousel: CarouselConfig? = null) {
    fun replay(host: ComposeHost, sample: (String) -> Unit) {
        val d = ComposeHost.RenderScale.toFloat()
        val point = if (field != null) Offset(84*d,124*d) else Offset(184*d,84*d)
        for (tick in 1..80) {
            val time = tick * 16000L
            host.advanceTo(time)
            if (tick <= deltas.size) {
                val phase = when(tick) {
                    1 -> PointerEventType.PanStart
                    deltas.size -> PointerEventType.PanEnd
                    else -> PointerEventType.PanMove
                }
                val amount = deltas[tick - 1] * d
                val vector = if (field != null) Offset(0f, amount) else Offset(amount, 0f)
                host.scene.sendPointerEvent(phase, point, timeMillis = 1000 + time / 1000, panGestureOffset = vector)
                host.scheduler.runCurrent()
                host.writer.record(time, "input", "$phase $vector")
            }
            host.frame(time)
            if (tick <= 12 || tick % 5 == 0) sample("time-$time")
        }
    }
}

@ParitySuite("pager-pan")
class PagerPanCases {
    @ParityScenario("dynamic") suspend fun dynamic(writer: CaptureWriter) {
        val config = writer.readConfig<PagerPanConfig>()
        if (config.field != null) ScrollFieldCases().capture(writer, config)
        else CarouselCases().capture(writer, config)
        check(writer.samples.last().id == "time-1280000") { "Pan replay ended before the last release sample" }
    }
}

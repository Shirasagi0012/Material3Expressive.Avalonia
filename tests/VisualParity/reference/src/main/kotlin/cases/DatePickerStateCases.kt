@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3Api::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.LocalSaveableStateRegistry
import androidx.compose.runtime.saveable.SaveableStateRegistry
import java.time.LocalDate
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class DateStateConfig(val range: Boolean, val partial: Boolean, val culture: String)

@ParitySuite("date-picker-state")
class DatePickerStateCases {
    @ParityScenario("restore")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<DateStateConfig>()
        fun utc(year: Int, month: Int, day: Int) = LocalDate.of(year, month, day).toEpochDay() * 86400000L
        fun day(value: Long?) = value?.let { it / 86400000L + 719162 }?.toDouble() ?: -1.0
        val previous = Locale.getDefault()
        Locale.setDefault(Locale.forLanguageTag(c.culture))
        try {
            ComposeHost(writer, 400, 640).use { host ->
                val start = utc(2024, 2, 29)
                val initial = utc(2024, 5, 7)
                var registry = SaveableStateRegistry(null) { true }
                lateinit var single: DatePickerState
                lateinit var range: DateRangePickerState
                fun mount() = host.mount {
                    CompositionLocalProvider(LocalSaveableStateRegistry provides registry) {
                        val family = remember { CaseDefaults.font(writer) }
                        MaterialTheme(colorScheme = lightColorScheme(), typography = Typography(fontFamily = family)) {
                            Box(Modifier.fillMaxSize().background(Color.White)) {
                                if (c.range) {
                                    range = rememberDateRangePickerState(start, if (c.partial) null else utc(2024,3,2), initial, 2023..2025)
                                    DateRangePicker(range)
                                } else {
                                    single = rememberDatePickerState(start, initial, 2023..2025)
                                    DatePicker(single)
                                }
                            }
                        }
                    }
                }
                mount()
                host.frame(0)
                fun sample(id: String) {
                    val years = if (c.range) range.yearRange else single.yearRange
                    val mode = if (c.range) range.displayMode else single.displayMode
                    writer.submit(host.snapshot(id, id, listOf(ProbePoint("picker", "date-picker", null, listOf(
                        number("month", day(if (c.range) range.displayedMonthMillis else single.displayedMonthMillis), "day"),
                        number("start", day(if (c.range) range.selectedStartDateMillis else single.selectedDateMillis), "day"),
                        number("end", day(if (c.range) range.selectedEndDateMillis else null), "day"),
                        number("firstYear", years.first.toDouble(), "year"), number("lastYear", years.last.toDouble(), "year"),
                        flag("calendar", mode == DisplayMode.Picker)
                    ))), image = id == "initial" || id == "restored-calendar"))
                }
                var time = 0L
                fun change(id: String, action: () -> Unit) {
                    // Let outgoing calendar content finish its exit before browsing in input mode.
                    if (id == "browse-other-month") {
                        repeat(36) { time += 16000L; host.frame(time) }
                    }
                    time += 16000L
                    host.advanceTo(time)
                    action()
                    writer.record(time, "mutation", id)
                    host.frame(time)
                    sample(id)
                }
                fun switch(mode: DisplayMode) { if (c.range) range.displayMode = mode else single.displayMode = mode }
                fun month(value: Long) { if (c.range) range.displayedMonthMillis = value else single.displayedMonthMillis = value }
                fun restore() {
                    val saved = registry.performSave()
                    host.mount { }
                    registry = SaveableStateRegistry(saved) { true }
                    mount()
                }
                sample("initial")
                change("input") { switch(DisplayMode.Input) }
                change("browse-other-month") { month(utc(2025,6,18)) }
                change("reject-outside-year") { month(utc(2026,1,1)) }
                change("restore-input") { restore() }
                change("calendar") { switch(DisplayMode.Picker) }
                change("restored-calendar") { restore() }
            }
        } finally { Locale.setDefault(previous) }
    }
}

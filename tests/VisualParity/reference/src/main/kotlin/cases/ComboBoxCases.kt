@file:OptIn(androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.focusable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.input.TextFieldLineLimits
import androidx.compose.foundation.text.input.rememberTextFieldState
import androidx.compose.material3.*
import androidx.compose.material3.internal.Icons
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.FocusManager
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable
data class ComboBoxConfig(val outlined: Boolean = false, val slots: Boolean = false, val label: Boolean = true,
    val enabled: Boolean = true, val error: Boolean = false, val dark: Boolean = false, val rtl: Boolean = false,
    val width: Double? = null, val height: Double? = null, val labelWidth: Double = 40.0, val labelHeight: Double = 12.0,
    val items: Int = 0, val selected: Int = -1, val action: String = "none", val matchAnchorWidth: Boolean = true, val itemWidth: Double = 48.0, val atEnd: Boolean = false, val menuMaxHeight: Double? = null,
    val expandedAlign: String = "Start", val minimizedAlign: String = "Start", val alwaysMinimized: Boolean = false, val above: Boolean = false, val affixes: String = "none", val shape: String = "none", val trailing: String = "arrow", val scopeLabel: Boolean = false)

@ParitySuite("combo-box")
class ComboBoxCases {
    @ParityScenario("static")
    suspend fun static(writer: CaptureWriter) {
        val config = writer.readConfig<ComboBoxConfig>()
        val menu = config.items > 0
        ComposeHost(writer, if (menu) 560 else 400, if (menu) 480 else 200).use { host ->
            val scene = FieldScene(config)
            host.mount { scene.Content() }
            host.frame(-1000)
            host.frame(0)
            if (menu) {
                FrameGrid(host).advanceTo(800000)
            }
            writer.submit(host.snapshot("initial", "initial", scene.measure()))
        }
    }

    @ParityScenario("changes")
    suspend fun changes(writer: CaptureWriter) {
        val config = writer.readConfig<ComboBoxConfig>()
        ComposeHost(writer, 400, 200).use { host ->
            val scene = FieldScene(config)
            host.mount { scene.Content() }
            host.frame(-1000)
            host.frame(0)
            fun sample(id: String) = writer.submit(host.snapshot(id, id, scene.measure(), image = config.action == "error" || config.action == "theme" || config.expandedAlign != "Start" || config.affixes != "none" || config.shape != "none" || config.trailing != "arrow" || config.scopeLabel))
            val frameGrid = FrameGrid(host)
            fun change(time: Long, id: String, action: () -> Unit) {
                frameGrid.advanceTo(time); action(); writer.record(time, "mutation", id); host.draw(); host.frame(time); sample(id)
            }
            sample("initial")
            change(1000, "start") {
                when (config.action) {
                    "error" -> scene.error = true
                    "theme" -> scene.dark = true
                    "shape" -> scene.shapeKind = "percent"
                    else -> scene.requester.requestFocus()
                }
            }
            listOf(16000L, 32000L, 64000L).forEach { frameGrid.advanceTo(it); sample("time-$it") }
            if (config.action == "reverse") change(65000, "reverse") { scene.focusManager.clearFocus() }
            if (config.action == "disable") change(65000, "disable") { scene.enabled = false }
            listOf(96000L, 160000L, 240000L, 400000L, 800000L).forEach { frameGrid.advanceTo(it); sample("time-$it") }
        }
    }

    internal class FieldScene(val config: ComboBoxConfig) {
        val field = Probe()
        val probes = linkedMapOf<String, Probe>()
        val menuProbe = Probe()
        val itemProbes = List(config.items) { Probe() }
        val requester = FocusRequester()
        lateinit var focusManager: FocusManager
        var enabled by mutableStateOf(config.enabled)
        var error by mutableStateOf(config.error)
        var dark by mutableStateOf(config.dark)
        var expanded by mutableStateOf(config.items > 0 && config.action !in setOf("open-close", "reopen", "interrupt"))
        var shapeKind by mutableStateOf(config.shape)
        var progress = 0f

        @Composable fun Slot(name: String, width: Double, height: Double, labelProgress: Float = 1f) {
            val probe = remember(name) { Probe() }
            SideEffect { probes[name] = probe }
            DisposableEffect(probe) { onDispose { if (probes[name] === probe) probes.remove(name) } }
            val modifier = probe.modifier().size(width.toFloat().dp, height.toFloat().dp)
            val color = LocalContentColor.current
            if (config.scopeLabel && name == "label") {
                Canvas(modifier) {
                    val w = size.width * (.25f + .75f * labelProgress.coerceIn(0f, 1f))
                    drawRect(color, androidx.compose.ui.geometry.Offset((size.width - w) / 2, 0f),
                        androidx.compose.ui.geometry.Size(w, size.height))
                }
            } else Box(modifier.background(color))
        }

        @Composable fun Content() {
            focusManager = LocalFocusManager.current
            MaterialTheme(colorScheme = if (dark) darkColorScheme() else lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                CompositionLocalProvider(LocalLayoutDirection provides if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = if (config.atEnd) Alignment.BottomEnd else if (config.items > 0) Alignment.TopCenter else Alignment.Center) {
                        Box(if (config.atEnd) Modifier.padding(start=8.dp,end=8.dp,bottom=32.dp) else Modifier.padding(top = if (config.items > 0) 32.dp else 0.dp)) {
                            // Field colors follow TextField, which is the accepted palette. The menu is the
                            // read-only sample: standard group container, standalone shape, selectable rows.
                            ExposedDropdownMenuBox(expanded = expanded, onExpandedChange = { expanded = it }) {
                                var modifier = field.modifier().menuAnchor(ExposedDropdownMenuAnchorType.PrimaryNotEditable).focusRequester(requester)
                                if (config.width != null) modifier = modifier.width(config.width.toFloat().dp)
                                if (config.height != null) modifier = modifier.height(config.height.toFloat().dp)
                                fun alignment(value: String) = when (value) {
                                    "Center" -> Alignment.CenterHorizontally
                                    "End" -> Alignment.End
                                    else -> Alignment.Start
                                }
                                val minimized = alignment(config.minimizedAlign)
                                val expandedAlignment = alignment(config.expandedAlign)
                                val position = when {
                                    config.above -> TextFieldLabelPosition.Above(minimized)
                                    config.outlined -> TextFieldLabelPosition.Cutout(config.alwaysMinimized, minimized, expandedAlignment)
                                    else -> TextFieldLabelPosition.Inside(config.alwaysMinimized, minimized, expandedAlignment)
                                }
                                val label: (@Composable TextFieldLabelScope.() -> Unit)? = if (config.label) {
                                    { progress = labelMinimizedProgress; Slot("label", config.labelWidth, config.labelHeight, progress) }
                                } else null
                                val leading: (@Composable () -> Unit)? = if (config.slots) ({ Slot("leading", 24.0, 24.0) }) else null
                                val supporting: (@Composable () -> Unit)? = if (config.slots) ({ Slot("supporting", 60.0, 12.0) }) else null
                                val prefix: (@Composable () -> Unit)? = if (config.affixes in setOf("prefix", "both"))
                                    ({ Slot("prefix", 28.0, 16.0) }) else null
                                val suffix: (@Composable () -> Unit)? = if (config.affixes in setOf("suffix", "both"))
                                    ({ Slot("suffix", 36.0, 12.0) }) else null
                                val showSelectedItem = config.action == "selected-content"
                                val state = rememberTextFieldState(if (showSelectedItem) config.selected.toString() else "")
                                val trailing: (@Composable () -> Unit)? = when (config.trailing) {
                                    "none" -> null
                                    "wide", "custom" -> ({ Slot("trailing", if (config.trailing == "wide") 72.0 else 20.0, 18.0) })
                                    else -> ({ ExposedDropdownMenuDefaults.TrailingIcon(expanded = expanded) })
                                }
                                val shape = if (shapeKind != "none") carouselTestShape(shapeKind)
                                    else if (config.outlined) OutlinedTextFieldDefaults.shape else TextFieldDefaults.shape
                                if (showSelectedItem) {
                                    // A native ComboBox renders the selected template in the field.
                                    // Let the real filled field decorator lay out the same row content.
                                    val interactions = remember { MutableInteractionSource() }
                                    val decorator = TextFieldDefaults.decorator(
                                        state, enabled, TextFieldLineLimits.SingleLine, null, interactions,
                                        labelPosition = position, label = label, trailingIcon = trailing
                                    )
                                    Box(modifier.defaultMinSize(TextFieldDefaults.MinWidth, TextFieldDefaults.MinHeight)
                                        .focusable(enabled, interactions), propagateMinConstraints = true) {
                                        decorator.Decoration {
                                            CompositionLocalProvider(LocalContentColor provides MaterialTheme.colorScheme.onSurface) {
                                                Box { Slot("value", config.itemWidth, 16.0) }
                                            }
                                        }
                                    }
                                } else if (config.outlined) OutlinedTextField(state = state, shape = shape, modifier = modifier, enabled = enabled, readOnly = true, isError = error,
                                    labelPosition = position, label = label, leadingIcon = leading, trailingIcon = trailing, supportingText = supporting, prefix = prefix, suffix = suffix,
                                    lineLimits = TextFieldLineLimits.SingleLine)
                                else TextField(state = state, shape = shape, modifier = modifier, enabled = enabled, readOnly = true, isError = error,
                                    labelPosition = position, label = label, leadingIcon = leading, trailingIcon = trailing, supportingText = supporting, prefix = prefix, suffix = suffix,
                                    lineLimits = TextFieldLineLimits.SingleLine)
                                if (config.items > 0) ExposedDropdownMenu(expanded = expanded, onDismissRequest = { expanded = false },
                                    matchAnchorWidth = config.matchAnchorWidth, modifier = when (config.action) {
                                        "width", "open-close", "reopen", "interrupt", "menu-cut", "menu-tonal", "baseline-menu", "menu-vibrant" -> menuProbe.modifier()
                                        "height" -> menuProbe.modifier().then(config.menuMaxHeight?.let { Modifier.heightIn(max = it.toFloat().dp) } ?: Modifier)
                                        else -> Modifier
                                    },
                                    containerColor = when (config.action) {
                                        "menu-vibrant" -> MenuDefaults.groupVibrantContainerColor
                                        "baseline-menu" -> MenuDefaults.containerColor
                                        "menu-cut" -> Color(0xff66bbaa)
                                        "menu-tonal" -> MaterialTheme.colorScheme.surface
                                        else -> MenuDefaults.groupStandardContainerColor
                                    },
                                    shape = when (config.action) {
                                        "baseline-menu" -> MenuDefaults.shape
                                        "menu-cut" -> carouselTestShape("asymmetric")
                                        "menu-tonal" -> carouselTestShape("rounded")
                                        else -> MenuDefaults.standaloneGroupShape
                                    },
                                    border = if (config.action in setOf("menu-cut", "menu-tonal")) androidx.compose.foundation.BorderStroke(2.dp, Color.Blue) else null,
                                    tonalElevation = if (config.action in setOf("menu-cut", "menu-tonal")) 6.dp else MenuDefaults.TonalElevation,
                                    shadowElevation = when (config.action) {
                                        "menu-cut" -> 0.dp
                                        "menu-tonal" -> 8.dp
                                        else -> MenuDefaults.ShadowElevation
                                    }) {
                                    repeat(config.items) { index ->
                                        if (config.action == "baseline-menu") DropdownMenuItem(
                                            text = { Box(itemProbes[index].modifier().size(config.itemWidth.toFloat().dp, 16.dp).background(LocalContentColor.current)) },
                                            onClick = {}, contentPadding = ExposedDropdownMenuDefaults.ItemContentPadding)
                                        else SelectableDropdownMenuItem(selected = index == config.selected, onClick = {},
                                            shapes = MenuDefaults.itemShape(index, config.items),
                                            colors = if (config.action == "menu-vibrant") MenuDefaults.selectableItemVibrantColors() else MenuDefaults.selectableItemColors(),
                                            text = { Box(itemProbes[index].modifier().size(config.itemWidth.toFloat().dp, 16.dp).background(LocalContentColor.current)) },
                                            selectedLeadingIcon = { Icon(Icons.Filled.Check, null, Modifier.size(MenuDefaults.LeadingIconSize)) },
                                            contentPadding = ExposedDropdownMenuDefaults.ItemContentPadding)
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        fun measure(): List<ProbePoint> {
            if (config.action == "height") return listOf(
                ProbePoint("field", "field", null, field.geometry().filter { it.name == "box" || it.name == "size" }),
                ProbePoint("menu", "menu", null, menuProbe.geometry().filter { it.name == "box" || it.name == "size" }))
            val presented = itemProbes.count { it.coordinates?.isAttached == true }
            if (config.items > 0 && presented != config.items) error("Expected ${config.items} menu markers, found $presented.")
            val result = mutableListOf(
                ProbePoint("field", "field", null, field.geometry().filter { it.name == "box" || it.name == "size" }),
                ProbePoint("state", "state", null, listOf(
                    flag("expanded", expanded, definition = "combo-box.menu-expanded"),
                    number("items", presented.toDouble(), "count", definition = "combo-box.menu-items-presented"))))
            probes.forEach { (name, probe) -> result.add(ProbePoint(name, name, "field", probe.geometry().filter { it.name == "box" || it.name == "size" })) }
            if (config.label) result.add(ProbePoint("motion", "motion", "field", listOf(
                number("labelProgress", progress.toDouble(), "ratio", category = "motion", definition = "combo-box.label-minimized-progress"))))
            if (config.action in setOf("menu-cut", "menu-tonal", "baseline-menu", "menu-vibrant"))
                result.add(ProbePoint("menu", "menu", null, menuProbe.geometry().filter { it.name == "box" || it.name == "size" }))
            if(config.action == "width") result += ProbePoint("menu","menu",null,listOf(
                number("width",checkNotNull(menuProbe.coordinates).size.width / ComposeHost.RenderScale.toDouble(),"dip")))
            itemProbes.forEachIndexed { index, probe ->
                result.add(ProbePoint("item-$index", "content", "field", probe.geometry().filter { it.name == "box" || it.name == "size" }))
            }
            return result
        }
    }
}

@ParitySuite("combo-box-baseline-menu")
class ComboBoxBaselineMenuCases {
    @ParityScenario("static") suspend fun capture(writer: CaptureWriter) = ComboBoxCases().static(writer)
}

@ParitySuite("combo-box-menu-surface")
class ComboBoxMenuSurfaceCases {
    @ParityScenario("static") suspend fun capture(writer: CaptureWriter) = ComboBoxCases().static(writer)
}

@ParitySuite("combo-box-menu-width")
class ComboBoxMenuWidthCases {
    @ParityScenario("static") suspend fun capture(writer: CaptureWriter) = ComboBoxCases().static(writer)
}

@ParitySuite("combo-box-menu-height")
class ComboBoxMenuHeightCases {
    @ParityScenario("static") suspend fun capture(writer: CaptureWriter) = ComboBoxCases().static(writer)
}

@ParitySuite("combo-box-menu-motion")
class ComboBoxMenuMotionCases {
    @ParityScenario("motion")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<ComboBoxConfig>()
        ComposeHost(writer, 560, 480).use { host ->
            val scene = ComboBoxCases.FieldScene(config)
            host.mount { scene.Content() }
            host.frame(-1000)
            host.frame(0)
            val frameGrid = FrameGrid(host)
            fun sample(id: String) {
                val presented = scene.menuProbe.coordinates?.isAttached == true
                val points = mutableListOf(ProbePoint("state", "state", null, listOf(
                    flag("expanded", scene.expanded), flag("presented", presented))))
                if (presented) points += ProbePoint("menu", "menu", null,
                    scene.menuProbe.geometry().filter { it.name == "box" || it.name == "size" })
                writer.submit(host.snapshot(id, id, points))
            }
            fun at(time: Long, id: String, expanded: Boolean? = null) {
                frameGrid.advanceTo(time)
                if (expanded != null) {
                    scene.expanded = expanded
                    writer.record(time, "mutation", id)
                    host.draw()
                    host.frame(time)
                }
                sample(id)
            }
            sample("initial")
            at(1000, "open", true)
            at(16000, "first-frame")
            at(64000, "entering")
            val close = if (config.action == "interrupt") 65000L else 801000L
            if (close == 801000L) at(800000, "fully-open")
            at(close, "close", false)
            at(close + 31000, "exiting")
            if (config.action == "reopen") at(close + 32000, "reopen", true)
            at(close + 95000, "later")
            at(close + 800000, "final")
        }
    }
}

@ParitySuite("combo-box-label-position")
class ComboBoxLabelPositionCases {
    @ParityScenario("changes")
    suspend fun capture(writer: CaptureWriter) = ComboBoxCases().changes(writer)
}

@ParitySuite("combo-box-affix")
class ComboBoxAffixCases {
    @ParityScenario("changes")
    suspend fun capture(writer: CaptureWriter) = ComboBoxCases().changes(writer)
}

@ParitySuite("combo-box-field-shape")
class ComboBoxFieldShapeCases {
    @ParityScenario("static")
    suspend fun static(writer: CaptureWriter) = ComboBoxCases().static(writer)
    @ParityScenario("changes")
    suspend fun changes(writer: CaptureWriter) = ComboBoxCases().changes(writer)
}

@ParitySuite("combo-box-trailing-icon")
class ComboBoxTrailingIconCases {
    @ParityScenario("static")
    suspend fun capture(writer: CaptureWriter) = ComboBoxCases().static(writer)
}

@ParitySuite("combo-box-label-scope")
class ComboBoxLabelScopeCases {
    @ParityScenario("changes")
    suspend fun capture(writer: CaptureWriter) = ComboBoxCases().changes(writer)
}

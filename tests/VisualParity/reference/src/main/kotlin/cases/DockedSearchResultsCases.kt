@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class DockedResultsConfig(val reverse: Boolean)

@ParitySuite("docked-search-results")
class DockedSearchResultsCases {
    @ParityScenario("catalog") suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<DockedResultsConfig>()
        val context = object : PlatformContext by PlatformContext.Empty() {
            override val windowInfo = object : WindowInfo by PlatformContext.Empty().windowInfo {
                override val containerSize = IntSize(420 * ComposeHost.RenderScale, 600 * ComposeHost.RenderScale)
                override val isWindowFocused = true
            }
        }
        val components = listOf("Button", "Card", "DatePicker", "DockedSearchBar", "ListItem", "NavigationRail", "Slider", "TextField", "TimeScroll")
        val bar = Probe()
        val input = Probe()
        val viewport = Probe()
        val rows = components.associateWith { Probe() }
        var query by mutableStateOf("Card")
        var expanded by mutableStateOf(false)
        ComposeHost(writer, 420, 600, context).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), typography = Typography(fontFamily = CaseDefaults.font(writer))) {
                    Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                        DockedSearchBar(inputField = {
                            SearchBarDefaults.InputField(query = query, onQueryChange = { query = it }, onSearch = {},
                                expanded = expanded, onExpandedChange = { expanded = it }, placeholder = { Text("搜索组件") },
                                leadingIcon = { glyph(false) }, modifier = input.modifier())
                        }, expanded = expanded, onExpandedChange = { expanded = it }, modifier = bar.modifier()) {
                            Column(viewport.modifier().verticalScroll(rememberScrollState())) {
                                val matches = components.filter { it.contains(query, ignoreCase = true) }
                                for (name in matches) key(name) {
                                    ListItem(content = { Text(name) }, supportingContent = { Text("Material 3 组件") },
                                        leadingContent = { glyph(true) }, colors = ListItemDefaults.colors(containerColor = Color.Transparent),
                                        modifier = rows.getValue(name).modifier().clickable { query = name; expanded = false }
                                            .fillMaxWidth().padding(horizontal = 16.dp, vertical = 4.dp))
                                }
                                if (matches.isEmpty()) Text("没有匹配的组件", Modifier.padding(16.dp))
                            }
                        }
                    }
                }
            }
            host.frame(0)
            fun sample(id: String) = writer.submit(host.snapshot(id, id, listOf(
                ProbePoint("bar", "docked-search-bar", null, bar.geometry()),
                ProbePoint("input", "input-slot", "bar", input.geometry()),
                ProbePoint("results", "search-results", "bar", listOf(
                    number("rows", rows.values.count { it.coordinates?.isAttached == true }.toDouble(), "count", definition = "search-results.presented-suggestions"),
                    text("query", query, "text", "search-results.query")))
            ) + if (viewport.coordinates?.isAttached == true)
                listOf(ProbePoint("viewport", "results-slot", "bar", viewport.geometry()))
            else emptyList()))
            val frameGrid = FrameGrid(host)
            fun at(time: Long, id: String = "time-$time", action: () -> Unit = {}) {
                frameGrid.advanceTo(time)
                action()
                host.draw()
                sample(id)
            }
            sample("initial")
            at(1000, "open") { expanded = true }
            at(208000)
            at(209000, "all") { query = "" }
            at(224000); at(240000)
            at(241000, "empty") { query = "xyz" }
            at(256000); at(272000)
            at(273000, "one") { query = "Card" }
            at(274000, "latest") { query = "" }
            if (c.reverse) at(275000, "close") { expanded = false }
            at(288000); at(320000); at(416000)
            at(417000, "short") { query = "Card" }
            if (c.reverse) at(418000, "reopen") { expanded = true }
            at(432000); at(480000); at(640000); at(1120000)
        }
    }

    @Composable private fun glyph(star: Boolean) {
        // The pinned material3 samples depend on material-icons-extended 1.7.8.
        // Path data from its core Filled.Search and Filled.Star vectors.
        val icon = remember(star) {
            val data = if (star) "M12 17.27L18.18 21l-1.64-7.03L22 9.24l-7.19-.61L12 2 9.19 8.63 2 9.24l5.46 4.73L5.82 21z"
                else "M15.5 14h-.79l-.28-.27C15.41 12.59 16 11.11 16 9.5C16 5.91 13.09 3 9.5 3S3 5.91 3 9.5S5.91 16 9.5 16c1.61 0 3.09-.59 4.23-1.57l.27.28v.79l5 4.99L20.49 19l-4.99-5zM9.5 14C7.01 14 5 11.99 5 9.5S7.01 5 9.5 5S14 7.01 14 9.5S11.99 14 9.5 14z"
            ImageVector.Builder(defaultWidth = 24.dp, defaultHeight = 24.dp, viewportWidth = 24f, viewportHeight = 24f)
                .addPath(PathParser().parsePathString(data).toNodes(), fill = SolidColor(Color.Black)).build()
        }
        Icon(icon, contentDescription = null)
    }
}

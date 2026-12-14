package parity

import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.semantics.*

// Both input paths observe the actual ClockDialNode mounted by TimePicker.
internal class ClockProbe(probe: Probe) {
    private fun findDial(layout: Any): Any? {
        val head = checkNotNull(field(checkNotNull(field(layout, "nodes")), "head"))
        generateSequence(head) { field(it, "child") }
            .firstOrNull { it.javaClass.simpleName == "ClockDialNode" }?.let { return it }
        return layoutChildren(layout).firstNotNullOfOrNull(::findDial)
    }

    private val root = checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode"))
    private val dial = checkNotNull(findDial(root))
    val coordinates get() = checkNotNull(field(dial, "coordinator")) as LayoutCoordinates
    private val analog = checkNotNull(field(dial, "state"))
    private val readAngle = analog.javaClass.getMethod("getCurrentAngle")
    val angle get() = (readAngle.invoke(analog) as Number).toDouble()

    val labels get() = buildList<SemanticsConfiguration> {
        fun visit(node: Any) {
            cachedSemantics(node)?.takeIf { it.contains(SemanticsProperties.TraversalIndex) }?.let { add(it) }
            layoutChildren(node).forEach(::visit)
        }
        visit(root)
    }

    // A state write can precede recomposition of the two Text nodes.
    val digits get() = buildList<String> {
        fun visit(node: Any, inSelector: Boolean) {
            val semantics = cachedSemantics(node)
            val selector = inSelector || semantics?.getOrNull(SemanticsProperties.Role) == Role.RadioButton
            if (selector) semantics?.getOrNull(SemanticsProperties.Text)?.singleOrNull()?.let { add(it.text) }
            layoutChildren(node).forEach { visit(it, selector) }
        }
        visit(root, false)
        check(size == 2) { "Expected hour and minute selector text, found $this" }
    }.joinToString(":")
}

// The fixed Core ToggleableNode shares a layout node with the button
// background. AM and PM have absolute layout order, including in RTL.
internal fun periodCoordinates(picker: Probe): List<LayoutCoordinates> = buildList {
    fun visit(layout: Any) {
        val head = checkNotNull(field(checkNotNull(field(layout, "nodes")), "head"))
        generateSequence(head) { field(it, "child") }
            .filter { it.javaClass.simpleName == "ToggleableNode" }
            .forEach { add(checkNotNull(field(it, "coordinator")) as LayoutCoordinates) }
        layoutChildren(layout).forEach(::visit)
    }
    visit(checkNotNull(field(checkNotNull(picker.coordinates), "layoutNode")))
}

internal fun periodMotion(node: Any): List<Measurement> {
    val outer = checkNotNull(field(checkNotNull(field(node, "nodes")), "outerCoordinator"))
    val elevation = generateSequence(outer) { coordinator -> field(coordinator, "wrapped") }
        .mapNotNull { coordinator -> field(coordinator, "layer") }
        .maxOf { layer -> ownedGraphicsLayer(layer).shadowElevation.toDouble() }
    return listOf(
        number("shadowElevation", elevation / ComposeHost.RenderScale, category = "motion", definition = "button.shadow-elevation"),
        buttonStateLayer(node))
}

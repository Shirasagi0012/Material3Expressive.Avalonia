package parity

import androidx.compose.animation.core.Animatable
import androidx.compose.ui.graphics.layer.GraphicsLayer
import androidx.compose.ui.node.DelegatingNode
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.semantics.SemanticsConfiguration

// Fixed Core LayoutNode.children is internal and returns List<LayoutNode> in layout order.
// Reading the public semanticsConfiguration getter could calculate semantics during capture.
// Read only the cache and keep a missing field or changed signature a hard failure.
internal fun layoutChildren(node: Any): List<Any> {
    val children = node.javaClass.methods.single {
        it.name.startsWith("getChildren$") && it.parameterCount == 0
    }.invoke(node) as List<*>
    return children.requireNoNulls()
}

internal fun cachedSemantics(node: Any): SemanticsConfiguration? =
    field(node, "_semanticsConfiguration") as SemanticsConfiguration?

/** The node and its descendants, in preorder, without merging or invoking actions. */
internal fun semanticsUnder(coordinates: LayoutCoordinates?): List<SemanticsConfiguration> = buildList {
    fun visit(node: Any) {
        cachedSemantics(node)?.let { add(it) }
        layoutChildren(node).forEach(::visit)
    }
    visit(checkNotNull(field(checkNotNull(coordinates), "layoutNode")))
}

// Core's internal GraphicsLayerOwnerLayer holds the actual public layer. Read its
// committed values without rebuilding a modifier, outline or graphics layer.
internal fun ownedGraphicsLayer(ownerLayer: Any): GraphicsLayer =
    field(ownerLayer, "graphicsLayer") as GraphicsLayer

// The pinned Core uses Modifier.Node.child both for the outer chain and for
// delegated siblings. Only the RippleNode's state layer owns this animation.
internal fun buttonStateLayer(layoutNode: Any): Measurement {
    fun ripple(head: Any?): Any? =
        generateSequence(head) { field(it, "child") }.firstNotNullOfOrNull { node ->
            when {
                node.javaClass.name == "androidx.compose.material3.ripple.CommonRippleNode" -> node
                node is DelegatingNode -> ripple(field(node, "delegate"))
                else -> null
            }
        }

    val head = field(checkNotNull(field(layoutNode, "nodes")), "head")
    val alpha = field(checkNotNull(ripple(head)) { "Missing button ripple" }, "animatedAlpha") as Animatable<*, *>
    return number("stateLayerAlpha", (alpha.value as Float).toDouble(), "ratio",
        category = "motion", definition = "button.state-layer-alpha")
}

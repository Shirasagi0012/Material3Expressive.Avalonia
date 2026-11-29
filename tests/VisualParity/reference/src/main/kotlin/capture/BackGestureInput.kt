package parity

import androidx.navigationevent.NavigationEvent
import androidx.navigationevent.NavigationEventInput

internal class BackGestureInput(private val edge: Int = NavigationEvent.EDGE_LEFT) : NavigationEventInput() {
    fun start() = dispatchOnBackStarted(NavigationEvent(swipeEdge = edge, progress = 0f))
    fun move(progress: Float) = dispatchOnBackProgressed(NavigationEvent(swipeEdge = edge, progress = progress))
    fun cancel() = dispatchOnBackCancelled()
    fun finish() = dispatchOnBackCompleted()
}

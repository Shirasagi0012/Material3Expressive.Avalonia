package parity

import androidx.navigationevent.NavigationEvent
import androidx.navigationevent.NavigationEventInput

internal class BackGestureInput(private val edge: Int = NavigationEvent.EDGE_LEFT) : NavigationEventInput() {
    fun start(touchY: Float = 0f) = dispatchOnBackStarted(NavigationEvent(touchY = touchY, swipeEdge = edge, progress = 0f))
    fun move(progress: Float, touchY: Float = 0f) = dispatchOnBackProgressed(NavigationEvent(touchY = touchY, swipeEdge = edge, progress = progress))
    fun cancel() = dispatchOnBackCancelled()
    fun finish() = dispatchOnBackCompleted()
}

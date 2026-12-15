@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.ui.platform.PlatformInsets
import androidx.compose.ui.platform.PlatformWindowInsets

// PlatformWindowInsets.excluding() defaults to returning this on the empty JVM
// platform. Once we supply actual bars or an IME, keep the live getters but
// exclude what a parent layer has handled, as in WindowInsetsManager.ios.kt.
internal class CaptureWindowInsets(
    private val bars: () -> PlatformInsets,
    private val keyboard: () -> PlatformInsets = { PlatformInsets.Zero }
) : PlatformWindowInsets {
    override val systemBars get() = bars()
    override val ime get() = keyboard()

    override fun excluding(safeInsets: Boolean, ime: Boolean): PlatformWindowInsets =
        if (!safeInsets && !ime) this else CaptureWindowInsets(
            if (safeInsets) { -> PlatformInsets.Zero } else bars,
            if (ime) { -> PlatformInsets.Zero } else keyboard
        )
}

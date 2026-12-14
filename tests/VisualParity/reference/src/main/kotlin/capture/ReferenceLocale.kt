package parity

import java.util.Locale

// Each reference worker executes one case at a time. Locale.setDefault(locale)
// also resets DISPLAY and FORMAT, which may have had different initial values.
internal inline fun withReferenceLocale(locale: Locale?, capture: () -> Unit) {
    val previous = Locale.getDefault()
    val display = Locale.getDefault(Locale.Category.DISPLAY)
    val format = Locale.getDefault(Locale.Category.FORMAT)
    try {
        if (locale != null) Locale.setDefault(locale)
        capture()
    } finally {
        Locale.setDefault(previous)
        Locale.setDefault(Locale.Category.DISPLAY, display)
        Locale.setDefault(Locale.Category.FORMAT, format)
    }
}

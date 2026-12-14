package parity

import java.util.Locale

fun verifyReferenceLocale() {
    val initial = Locale.getDefault()
    val display = Locale.getDefault(Locale.Category.DISPLAY)
    val format = Locale.getDefault(Locale.Category.FORMAT)
    withReferenceLocale(Locale.US) {
        Locale.setDefault(Locale.Category.DISPLAY, Locale.JAPAN)
        Locale.setDefault(Locale.Category.FORMAT, Locale.FRANCE)
        withReferenceLocale(null) {
            check(Locale.getDefault(Locale.Category.FORMAT) == Locale.FRANCE)
            Locale.setDefault(Locale.GERMANY)
        }
        check(Locale.getDefault(Locale.Category.DISPLAY) == Locale.JAPAN)
        val failure = IllegalStateException("aborted capture")
        val caught = runCatching {
            withReferenceLocale(Locale.UK) {
                check(Locale.getDefault(Locale.Category.DISPLAY) == Locale.UK)
                check(Locale.getDefault(Locale.Category.FORMAT) == Locale.UK)
                throw failure
            }
        }.exceptionOrNull()
        check(caught === failure)
        check(Locale.getDefault() == Locale.US)
        check(Locale.getDefault(Locale.Category.DISPLAY) == Locale.JAPAN)
        check(Locale.getDefault(Locale.Category.FORMAT) == Locale.FRANCE)
    }
    check(Locale.getDefault() == initial)
    check(Locale.getDefault(Locale.Category.DISPLAY) == display)
    check(Locale.getDefault(Locale.Category.FORMAT) == format)
}

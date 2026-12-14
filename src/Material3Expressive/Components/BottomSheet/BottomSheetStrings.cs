// Bottom sheet semantics from Compose Multiplatform Core material3/l10n/*.kt,
// 81dc27113bb08670ce8db88a70bdb2bff2328c06. Copyright The Android Open Source Project.
// Licensed under Apache-2.0 (LICENSE.txt). JSON preserves the upstream locale mapping.
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

internal static class BottomSheetStrings
{
    private static readonly MaterialTranslations Translations = new("Material3Expressive.Components.BottomSheet.BottomSheetStrings.json");

    internal static string Get(string key) => Translations.GetByCultureName(key);
}

# Upstream baseline selection and verification

The [baseline manifest](upstream-baseline.json) pins the implementation sources and the
[VisualParity producer](../tests/VisualParity/README.md). The pins identify the target.
Each component's INTERNALS.md records its porting decisions and verification boundaries.
Earlier captures retain their original baseline hash.

## Selected commits

The [Compose Multiplatform 1.13.0 release](https://github.com/JetBrains/compose-multiplatform/releases/tag/v1.13.0)
maps Material3, Compose and Adaptive to three distinct AndroidX releases. Use the field
for the module being read, even when multiple modules live in the same checkout.

| Source | Manifest field | Version | Git commit |
| --- | --- | --- | --- |
| AndroidX Material3, ripple, navigation suite and window size class | `androidx.commit` | 1.5.0 | [919e948eaa35](https://github.com/androidx/androidx/commit/919e948eaa351c590e7e6fc89d4014fad7a6e78c) |
| AndroidX Compose UI, Foundation, runtime and animation | `androidx.composeCommit` | 1.13.0 | [ac6d2ce3d991](https://github.com/androidx/androidx/commit/ac6d2ce3d991b07d9b981d616bddc6d3ab461eab) |
| AndroidX Material3 Adaptive | `adaptive.androidxCommit` | 1.4.0-alpha03 | [988ac9734e82](https://github.com/androidx/androidx/commit/988ac9734e8223273eb7f186ee1639ee68deb025) |
| JetBrains Compose Multiplatform Core | `composeMultiplatformCore.commit` | v1.13.0 | [81dc27113bb0](https://github.com/JetBrains/compose-multiplatform-core/commit/81dc27113bb08670ce8db88a70bdb2bff2328c06) |

See the Core integrations for [Material3](https://github.com/JetBrains/compose-multiplatform-core/pull/3642),
[Compose](https://github.com/JetBrains/compose-multiplatform-core/pull/3643) and
[Adaptive](https://github.com/JetBrains/compose-multiplatform-core/pull/3485).
The Compose commit differs from the Material3 1.5.0 source JAR in 14 common files.
Conversely, the Material3 commit differs from animation 1.13.0 in four common files.
The release plugin lives in a separate repository from the Core implementation.

## Source verification

For each `sourceArtifacts` entry, verify the downloaded JAR's SHA-256, select the
repository by `repositoryKey` and resolve `commitField` from the manifest root. Map each
scoped `<sourceSet>/<package>/<file>.kt` to
`<modulePath>/src/<sourceSet>/kotlin/<package>/<file>.kt`. Compare the original bytes
with the Git blob at the selected commit without whitespace normalization.
AndroidX uses commonMain. The desktop comparison covers all packaged Kotlin source sets.

| Module | AndroidX matches | Core matches |
| --- | ---: | ---: |
| Material3 | 245 / 245 | 349 / 349 |
| Material3 ripple | 5 / 5 | 6 / 6 |
| Animation core | 36 / 36 | 41 / 41 |
| Animation | 30 / 30 | 33 / 33 |
| Adaptive | 4 / 4 | 5 / 5 |
| Adaptive layout | 33 / 33 | 112 / 112 |
| Adaptive navigation | 2 / 2 | 2 / 2 |
| Adaptive navigation3 | 5 / 5 | 5 / 5 |

### Known differences between the selected source commits

- Material3 has 244 identical common files out of 245. In `internal/BasicTooltip.kt`,
  Core forces a non-focusable popup while AndroidX forwards the requested flag.
  [Tooltip](../src/Material3Expressive/Components/Tooltip/INTERNALS.md) follows Core.
- Ripple's five common files and Adaptive's 44 common files match.
- Animation core has 36 identical common files. Core additionally contains
  `internal/Arrays.kt`. Animation has 29 identical common files out of 30.
  The remaining difference is the JavaScript naming annotation and import in
  `SharedTransitionScope.kt`. The advanced Avalonia animation and predictive layout
  implementations retain their local contracts.
- A source match establishes provenance for those files. Native renderers, host
  behavior and component results require separate verification.

## Executable desktop reference

The [producer](../tests/VisualParity/reference/build.gradle.kts) pins the Gradle plugin,
UI, Foundation, runtime facade, animation and Material3 to 1.13.0. Adaptive has its own
desktop version, 1.4.0-alpha01. Its direct window-core and Navigation3 UI/runtime
dependencies follow the published module metadata. Skiko is 0.156.1.
Both JetBrains runtime-desktop and runtime-saveable-desktop facades contain only
META-INF and have the same file names as their AndroidX implementations. Both
coordinates are locked and verified. Only the implementations enter the flat
distribution directory and launcher classpaths.

Gradle resolves strict [Windows](../tests/VisualParity/reference/gradle.lockfile) and
[Linux](../tests/VisualParity/reference/gradle-linux-x64.lockfile) locks with shared
[artifact checksums](../tests/VisualParity/reference/gradle/verification-metadata.xml).
Linux x64 with JDK 21 ran the host tests and offscreen component captures at density 4
and font scale 1. The Windows dependency selection was resolved and packaged on Linux.
Windows native execution remains unverified for this release.

## Reading the pinned sources locally

Use the commands in [AGENTS.md](../AGENTS.md#上游源码) with the appropriate field.
The checkout can remain at the Material3 revision while other revisions are read by SHA.
The following example fetches the pins into a shallow checkout.

```powershell
$upstream = Get-Content docs/upstream-baseline.json -Raw | ConvertFrom-Json
$androidx = "$HOME/Projects/Others/androidx"
$core = "$HOME/Projects/Others/compose-multiplatform-core"
git -C $androidx fetch --depth=1 --filter=blob:none --no-tags origin $upstream.androidx.commit $upstream.androidx.composeCommit $upstream.adaptive.androidxCommit
git -C $core fetch --depth=1 --filter=blob:none --no-tags origin $upstream.composeMultiplatformCore.commit
git -C $androidx show "$($upstream.androidx.composeCommit):compose/animation/animation-core/src/commonMain/kotlin/androidx/compose/animation/core/Transition.kt"
```

<a id="consequences-for-the-current-rewrite"></a>

## Use and upgrades

Compare each old and new upstream pair before changing the local port. Check the
affected component's local fixes and intentional differences before adopting a change.
Update the manifest, producer checks, locks, artifact verification and this record
together. Rebuild both producers and prepare a fresh reference for the affected suite
or cases. Reference captures come from the pinned Compose executable.

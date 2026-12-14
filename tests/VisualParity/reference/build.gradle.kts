plugins {
    kotlin("jvm") version "2.3.20"
    id("org.jetbrains.compose") version "1.13.0"
    id("org.jetbrains.kotlin.plugin.compose") version "2.3.20"
    kotlin("plugin.serialization") version "2.3.20"
    application
}
// Native artifacts and dependency locks are platform-specific.
val referencePlatform = when {
    System.getProperty("os.name").startsWith("Windows") && System.getProperty("os.arch") == "amd64" -> "windows-x64"
    System.getProperty("os.name") == "Linux" && System.getProperty("os.arch") == "amd64" -> "linux-x64"
    else -> error("VisualParity reference supports Windows x64 and Linux x64 only.")
}
dependencies {
    implementation("org.jetbrains.compose.desktop:desktop-jvm-$referencePlatform:1.13.0")
    implementation("org.jetbrains.compose.material3:material3:1.13.0")
    implementation("org.jetbrains.compose.material3:material3-adaptive-navigation-suite-desktop:1.13.0") { isTransitive = false }
    implementation("org.jetbrains.compose.material3:material3-window-size-class-desktop:1.13.0") { isTransitive = false }
    implementation("androidx.window:window-core-jvm:1.5.0") { isTransitive = false }
    implementation("org.jetbrains.compose.material3.adaptive:adaptive-desktop:1.4.0-alpha01") { isTransitive = false }
    implementation("org.jetbrains.compose.material3.adaptive:adaptive-layout-desktop:1.4.0-alpha01") { isTransitive = false }
    implementation("org.jetbrains.compose.material3.adaptive:adaptive-navigation-desktop:1.4.0-alpha01") { isTransitive = false }
    implementation("org.jetbrains.compose.material3.adaptive:adaptive-navigation3-desktop:1.4.0-alpha01") { isTransitive = false }
    implementation("org.jetbrains.androidx.navigation3:navigation3-ui-desktop:1.1.0") { isTransitive = false }
    implementation("androidx.navigation3:navigation3-runtime-desktop:1.1.0") { isTransitive = false }
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-test:1.9.0")
    implementation("org.jetbrains.kotlinx:kotlinx-serialization-json:1.8.1")
    // Already pinned on the producer runtime path. Dialog keyboard scenarios use the
    // real desktop BackNavigationEventInput, whose supertype must be visible at compile time.
    compileOnly("androidx.navigationevent:navigationevent-desktop:1.1.1") { isTransitive = false }
    // Fetch only the matching native runtime at the pinned version.
    runtimeOnly("org.jetbrains.skiko:skiko-awt-runtime-$referencePlatform:0.156.1")
}
configurations.configureEach { exclude(group = "org.jetbrains.skiko", module = "skiko-awt-runtime-all") }
dependencyLocking {
    lockAllConfigurations()
    lockMode.set(LockMode.STRICT)
    if (referencePlatform == "linux-x64") lockFile.set(file("gradle-linux-x64.lockfile"))
}
application { mainClass = "parity.MainKt" }
// At 1.13.0 the JetBrains runtime facades contain only META-INF and have the same
// filenames as their AndroidX implementations. Keep both coordinates locked and
// verified, but ship only the implementations in the flat distribution classpath.
val runtimeFacades = configurations.runtimeClasspath.get().incoming.artifactView {
    componentFilter {
        it is ModuleComponentIdentifier && it.group == "org.jetbrains.compose.runtime" && it.version == "1.13.0" &&
            it.module in setOf("runtime-desktop", "runtime-saveable-desktop")
    }
}.files
distributions.main { contents { exclude { it.file in runtimeFacades } } }
tasks.startScripts { classpath = classpath!! - runtimeFacades }

java { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
kotlin { compilerOptions {
    jvmTarget.set(org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17)
    freeCompilerArgs.addAll("-opt-in=androidx.compose.material3.ExperimentalMaterial3ExpressiveApi",
        "-opt-in=androidx.compose.material3.ExperimentalMaterial3Api",
        "-opt-in=androidx.compose.ui.ExperimentalComposeUiApi")
} }
tasks.register("resolveLocks") {
    // Dev/hot-reload configurations are not part of the producer and pull unrelated tools.
    doLast { listOf("compileClasspath", "runtimeClasspath").forEach { configurations.getByName(it).resolve() } }
}

val hostTest by tasks.registering(JavaExec::class) {
    dependsOn(tasks.testClasses)
    classpath = sourceSets.test.get().runtimeClasspath
    mainClass.set("parity.ComposeHostTestsKt")
    systemProperty("java.awt.headless", "true")
}
tasks.check { dependsOn(hostTest) }

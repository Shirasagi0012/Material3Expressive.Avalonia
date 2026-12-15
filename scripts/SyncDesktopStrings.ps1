#Requires -Version 7.3
# Read the pinned Core source. Only -Update writes files. Each component owns
# the keys in its English object. Adding a key or another Material table needs no registry.
[CmdletBinding()]
param(
    [string]$CoreRepo = 'D:\source\compose-multiplatform-core',
    [switch]$Update
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$commit = (Get-Content "$root/docs/upstream-baseline.json" -Raw | ConvertFrom-Json).composeMultiplatformCore.commit
$library = "$root/src/Material3Expressive"

function Read-TranslationSource([string]$directory) {
    # Keep the tag mapping, including escaped function names such as Translations.`in`().
    $tags = [ordered]@{}
    $mapping = git -C $CoreRepo show "${commit}:$directory/Translations.kt"
    if ($LASTEXITCODE) { throw "Cannot read $directory at $commit" }
    foreach ($line in $mapping) {
        if ($line -notmatch '^\s*"([^"]*)" -> Translations\.`?(\w+)`?\(\)') { continue }
        $tag = $Matches[1].ToLowerInvariant().Replace('_','-')
        # MaterialTranslations.Get maps both modern names to their legacy aliases.
        if ($tag -in 'he','id') { continue }
        $tags[($tag ? $tag : 'en')] = $Matches[2]
    }

    $tables = @{}
    $body = git -C $CoreRepo grep --threads=1 -h -E '^(internal fun Translations\.|    Strings\.)' $commit -- "$directory/*.kt"
    if ($LASTEXITCODE) { throw "Cannot read translations from $directory" }
    foreach ($line in $body) {
        if ($line -match '^internal fun Translations\.`?(\w+)`?\(\) = mapOf\($') {
            $table = @{}
            $tables.Add($Matches[1], $table)
        } elseif ($line -match '^    Strings\.(\w+) to "((?:[^"\\]|\\["''$])*)",?$') {
            $key = $Matches[1].Replace('defaultPaneExpansion', '').Replace('defaultPaneTitle', 'PaneTitle')
            $value = $Matches[2] -creplace '\\(["''$])', '$1'
            # The adaptive strings and Lithuanian minutes have one unnumbered parameter.
            $value = $value -creplace '%(?:1\$)?[ds]', '{0}' -creplace '%2\$[sd]', '{1}'
            $table.Add($key, $value)
        } else {
            throw "Unrecognized translation in $directory [$line]"
        }
    }
    if (!$tags.Contains('en')) { throw "No default translation in $directory" }
    $locales = [ordered]@{}
    foreach ($tag in $tags.Keys) {
        if (!$tables.ContainsKey($tags[$tag])) { throw "Unresolved language $tag in $directory" }
        $locales[$tag] = $tables[$tags[$tag]]
    }
    return $locales
}

$material = Read-TranslationSource 'compose/material3/material3/src/skikoMain/kotlin/androidx/compose/material3/l10n'
$adaptive = Read-TranslationSource 'compose/material3/adaptive/adaptive-layout/src/skikoMain/kotlin/androidx/compose/material3/adaptive/l10n'
$platform = Read-TranslationSource 'compose/ui/ui/src/desktopMain/kotlin/androidx/compose/ui/platform/l10n'
$files = Get-ChildItem -Path "$library/Components/*/*Strings.json", "$library/Foundation/Overlays/*Strings.json"
if (!$files) { throw 'No desktop translation tables found' }
$stale = @()
foreach ($file in $files) {
    $data = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json -AsHashtable
    $source = switch ($file.Name) {
        'PaneStrings.json' { $adaptive }
        'ContextMenuStrings.json' { $platform }
        default { $material }
    }
    if (!$data['en']) { throw "No English keys in $($file.Name)" }
    foreach ($locale in $data.Keys) {
        if ($source.Contains($locale)) { continue }
        $legacy = @{ id = 'in'; he = 'iw' }[$locale]
        if (!$legacy -or !$data.Contains($legacy) -or
            (ConvertTo-Json $data[$locale] -Compress) -cne (ConvertTo-Json $data[$legacy] -Compress)) {
            throw "Unrecognized local language $locale in $($file.Name)"
        }
    }
    $output = [ordered]@{}
    $changes = @()
    # Keep the existing order of locales to avoid unrelated diffs.
    $locales = @($data.Keys | Where-Object { $source.Contains($_) })
    $locales += @($source.Keys | Where-Object { !$data.Contains($_) })
    foreach ($tag in $locales) {
        $row = [ordered]@{}
        foreach ($key in $data['en'].Keys) {
            $text = $source[$tag][$key]
            if ($null -eq $text) { throw "Missing upstream $tag.$key in $($file.Name)" }
            if (!$data.Contains($tag) -or $text -cne $data[$tag][$key]) { $changes += "$tag.$key" }
            $row[$key] = $text
        }
        if ($data.Contains($tag)) {
            foreach ($key in $data[$tag].Keys) {
                if (!$row.Contains($key)) { throw "Unknown local key $tag.$key in $($file.Name)" }
            }
        }
        $output[$tag] = $row
    }
    if ($changes.Count -or $data.Count -ne $output.Count) {
        $stale += $file.Name
        Write-Output "$($file.Name) locales $($data.Count) -> $($output.Count), $($changes.Count) entries differ ($($changes | Select-Object -First 2))"
        if ($Update) { $output | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $file.FullName -Encoding utf8NoBOM }
    }
}
if ($stale.Count -and !$Update) { throw "Outdated desktop translations in $($stale -join ', ')" }
Write-Output "$($files.Count) tables checked against $commit"

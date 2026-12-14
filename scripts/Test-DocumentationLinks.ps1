#Requires -Version 7.3
# Inline relative file and directory links in repository Markdown. Fragments and URLs
# are independent of the checked-out paths. Do not resolve paths through the network.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$files = git -C $root -c core.quotepath=false ls-files --cached --others --exclude-standard
if ($LASTEXITCODE -ne 0) { throw 'Could not list repository files.' }

# Compare Git spelling even on a case-insensitive Windows volume.
$paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
[void]$paths.Add('.')
foreach ($file in $files) {
    if (![IO.File]::Exists([IO.Path]::Combine($root, $file))) { continue }
    $path = $file
    while ($paths.Add($path) -and $path.Contains('/')) {
        $path = $path.Substring(0, $path.LastIndexOf('/'))
    }
}

$count = 0
$broken = foreach ($file in $files) {
    if ($file -notlike '*.md' -or !$paths.Contains($file)) { continue }
    $source = [IO.Path]::Combine($root, $file)
    $directory = [IO.Path]::GetDirectoryName($source)
    $fence = $null
    $line = 0
    foreach ($text in [IO.File]::ReadLines($source)) {
        $line++
        if ($text -match '^\s*(`{3,}|~{3,})') {
            if (!$fence) { $fence = $Matches[1] }
            elseif ($Matches[1].StartsWith($fence)) { $fence = $null }
            continue
        }
        if ($fence) { continue }

        foreach ($link in [regex]::Matches($text, '\]\(([^()]+)\)')) {
            $target = ($link.Groups[1].Value -split '[#?]| +["'']', 2)[0].Trim('<', '>')
            if (!$target -or $target -match '^(?:[\w+.-]+:|/|\$)') { continue }
            $target = [Uri]::UnescapeDataString($target)
            $absolute = [IO.Path]::GetFullPath($target, $directory)
            $relative = [IO.Path]::GetRelativePath($root, $absolute).Replace('\', '/').TrimEnd('/')
            $count++
            if (!$paths.Contains($relative)) { "$file($line) -> $target" }
        }
    }
}
if ($broken) { throw "Broken Markdown paths`n$($broken -join [Environment]::NewLine)" }
Write-Output "Verified $count local Markdown paths."

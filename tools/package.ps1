#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$version = ([xml](Get-Content -Raw -LiteralPath (Join-Path $root 'Directory.Build.props'))).SelectSingleNode('/Project/PropertyGroup/Version').InnerText.Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid release version.' }
$published = Join-Path $root "artifacts/publish/$version/win-x64"
$out = Join-Path $root 'artifacts/release'
$null = [IO.Directory]::CreateDirectory($out)
$name = "AHKFolio-$version-win-x64.zip"
$zip = Join-Path $out $name
$tmp = Join-Path $out ([guid]::NewGuid().ToString('N') + '.zip')

# Include runtime files explicitly; a developer's publish tree may also contain old files.
$sources = [ordered]@{}
foreach ($file in 'AHKFolio.exe','AHKFolio.dll','AHKFolio.Core.dll','AHKFolio.deps.json','AHKFolio.runtimeconfig.json','UI/Assets/Lucide-LICENSE.txt') {
    $sources[$file] = Join-Path $published $file
}
foreach ($file in 'LICENSE','THIRD-PARTY-NOTICES.md','START-HERE.txt') {
    $sources[$file] = Join-Path $root $(if ($file -eq 'START-HERE.txt') { 'docs/START-HERE.txt' } else { $file })
}
$privatePaths = @($root, $env:USERPROFILE, $env:TEMP) | Where-Object { $_ -and [IO.Path]::IsPathFullyQualified($_) }

try {
    $writer = [IO.Compression.ZipFile]::Open($tmp, 'Create')
    try {
        foreach ($entry in $sources.GetEnumerator()) {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($writer, $entry.Value, $entry.Key)
        }
    } finally { $writer.Dispose() }

    # Check the archive itself, including ASCII and unaligned UTF-16 strings in PE files.
    $reader = [IO.Compression.ZipFile]::OpenRead($tmp)
    try {
        if ($reader.Entries.Count -ne $sources.Count) { throw 'Unexpected archive contents.' }
        foreach ($entry in $reader.Entries) {
            if (!$sources.Contains($entry.FullName) -or $entry.Length -eq 0) { throw "Unexpected or empty ZIP entry: $($entry.FullName)" }
            $stream = $entry.Open()
            $bytes = [IO.MemoryStream]::new()
            try { $stream.CopyTo($bytes); $data = $bytes.ToArray() } finally { $bytes.Dispose(); $stream.Dispose() }
            $texts = @([Text.Encoding]::UTF8.GetString($data), [Text.Encoding]::Unicode.GetString($data), [Text.Encoding]::Unicode.GetString($data, 1, $data.Length - 1))
            foreach ($text in $texts) {
                foreach ($path in $privatePaths) {
                    if ($text.Contains($path, [StringComparison]::OrdinalIgnoreCase) -or $text.Contains($path.Replace('\','/'), [StringComparison]::OrdinalIgnoreCase)) { throw "Local path found in $($entry.FullName)." }
                }
                if ($text -match '(?i)[a-z]:[\\/]Users[\\/]') { throw "User profile path found in $($entry.FullName)." }
            }
        }
    } finally { $reader.Dispose() }
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $tmp).Hash.ToLowerInvariant()
    [IO.File]::Move($tmp, $zip, $true)
    [IO.File]::WriteAllText("$zip.sha256", "$hash  $name`n", [Text.Encoding]::ASCII)
    Write-Host "$name : $hash"
} finally { if ([IO.File]::Exists($tmp)) { [IO.File]::Delete($tmp) } }

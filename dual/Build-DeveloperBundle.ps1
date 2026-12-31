[CmdletBinding()]
param([string]$InputFolder = (Join-Path $PSScriptRoot '..\release'),
      [string]$OutputFolder = $InputFolder)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot
$chrome = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'extension\manifest.json') -Raw | ConvertFrom-Json).version
[xml]$project = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'host\StreamSnapHost.csproj') -Raw
[xml]$setupProject = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'setup\StreamSnapSetup.csproj') -Raw
$windows = $project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
if ($chrome -notmatch '^\d+(\.\d+){2}$' -or $windows -notmatch '^\d+(\.\d+){2}$' -or
    $windows -ne $setupProject.SelectSingleNode('/Project/PropertyGroup/Version').InnerText) { throw 'Unexpected release version' }

function Get-VerifiedZip([string]$name) {
    $f = Join-Path $InputFolder ($name + '.zip')
    $recorded = [regex]::Match((Get-Content -LiteralPath ($f + '.sha256') -Raw), '(?i)\A[0-9a-f]{64}(?=\s)').Value
    if (!$recorded -or (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ne $recorded) { throw "SHA-256 mismatch: $f" }
    $f
}

function Copy-ZipPayload($target,[string]$source,[string]$prefix,[string]$required) {
    $zip = [IO.Compression.ZipFile]::OpenRead($source)
    try {
        $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName.Replace('\','/')
            if ($name -notmatch '\A[A-Za-z0-9_.-]+(?:/[A-Za-z0-9_.-]+)*\z' -or
                ($name.Split('/') -contains '.') -or ($name.Split('/') -contains '..') -or !$seen.Add($name)) {
                throw "Unexpected ZIP entry: $name"
            }
            if (($prefix -eq 'extension' -and $name -match '\.(exe|dll|ps1)$') -or
                ($prefix -eq 'windows-host' -and $name -match '(^|/)manifest\.json$')) { throw "Mixed package entry: $name" }
            $dst = $target.CreateEntry("$prefix/$name",[IO.Compression.CompressionLevel]::Optimal)
            $i = $entry.Open()
            try { $o = $dst.Open(); try { $i.CopyTo($o) } finally { $o.Dispose() } } finally { $i.Dispose() }
        }
        if (!$seen.Contains($required)) { throw "Missing required entry: $required" }
    } finally { $zip.Dispose() }
}

$extensionZip = Get-VerifiedZip "streaming-snap-tool-$chrome-chrome-store"
$hostZip = Get-VerifiedZip "streaming-snap-tool-$windows-windows-host-x64"
$versionLabel = if ($chrome -eq $windows) { $chrome } else { "chrome-$chrome-windows-$windows" }
$name = "streaming-snap-tool-$versionLabel-developer-mode-bundle.zip"
[void][IO.Directory]::CreateDirectory($OutputFolder)
$dest = Join-Path $OutputFolder $name
if ((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath ($dest + '.sha256'))) { throw "Already exists: $dest" }
$guide = Join-Path $root 'docs\release\developer-mode'
$ai = Get-Content -LiteralPath (Join-Path $guide 'README.ai.md') -Raw
if ($ai -notmatch "(?m)^chrome_extension_version: $([regex]::Escape($chrome))\r?$" -or
    $ai -notmatch "(?m)^windows_host_version: $([regex]::Escape($windows))\r?$") { throw 'Update the developer-mode documentation before packaging' }
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("streamsnap-bundle-" + [guid]::NewGuid().ToString('N') + '.zip')
try {
    $out = [IO.Compression.ZipFile]::Open($tmp,[IO.Compression.ZipArchiveMode]::Create)
    try {
        Copy-ZipPayload $out $extensionZip 'extension' 'manifest.json'
        Copy-ZipPayload $out $hostZip 'windows-host' 'StreamSnapSetup.exe'
        foreach ($doc in @('README.md','README.ai.md')) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($out,(Join-Path $guide $doc),$doc)
        }
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($out,(Join-Path $root 'PRIVACY.md'),'PRIVACY.md')
    } finally { $out.Dispose() }
    [IO.File]::Copy($tmp,$dest,$false)
    $sha = (Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText(($dest + '.sha256'),("$sha  $name" + [Environment]::NewLine),[Text.UTF8Encoding]::new($false))
    Write-Output "$sha  $dest"
} finally {
    if ([IO.File]::Exists($tmp)) { [IO.File]::Delete($tmp) }
}

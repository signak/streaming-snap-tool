[CmdletBinding()]
param([string]$OutputFolder = (Join-Path $PSScriptRoot '..\release'), [switch]$ChromeOnly, [switch]$WindowsOnly, [string]$StoreExtensionId,
      [string]$SignTool, [string]$SigningThumbprint, [string]$TimestampUrl)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
if ($ChromeOnly -and $WindowsOnly) { throw 'Choose at most one package selector' }
if ($StoreExtensionId -and ($ChromeOnly -or $StoreExtensionId -cnotmatch '\A[a-p]{32}\z')) {
    throw 'Specify the official Chrome Web Store extension ID only for a Windows build'
}
$signing = $SignTool -or $SigningThumbprint -or $TimestampUrl
if ($signing -and ($ChromeOnly -or !$SignTool -or $SigningThumbprint -notmatch '\A[0-9a-fA-F]{40}\z' -or
    $TimestampUrl -notmatch '\Ahttps?://\S+\z')) {
    throw 'Windows signing requires SignTool, a 40-hex certificate thumbprint, and an RFC 3161 timestamp URL'
}
if ($signing) { $SignTool = (Get-Command $SignTool -CommandType Application -ErrorAction Stop).Source }
$storeBuild = @()
$storeBuild += "-p:StoreExtensionId=$StoreExtensionId"
$targets = @()
if (!$WindowsOnly) {
    $manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'extension\manifest.json') -Raw | ConvertFrom-Json
    if ($manifest.version -notmatch '^\d+\.\d+\.\d+$') { throw 'Unexpected extension version' }
    $extensionName = "streaming-snap-tool-$($manifest.version)-chrome-store"
    $targets += $extensionName
}
if (!$ChromeOnly) {
    [xml]$hostProject = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'host\StreamSnapHost.csproj') -Raw
    [xml]$setupProject = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'setup\StreamSnapSetup.csproj') -Raw
    $hostVersion = $hostProject.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    $setupVersion = $setupProject.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    if ($hostVersion -notmatch '^\d+\.\d+\.\d+$' -or $setupVersion -ne $hostVersion) { throw 'Windows versions must match' }
    $hostName = "streaming-snap-tool-$hostVersion-windows-host-x64"
    if ($StoreExtensionId) { $hostName += '-store-linked' }
    $targets += $hostName
}
[IO.Directory]::CreateDirectory($OutputFolder) | Out-Null
foreach ($target in $targets) {
    $file = Join-Path $OutputFolder "$target.zip"
    if ([IO.File]::Exists($file) -or [IO.File]::Exists($file + '.sha256')) { throw "Already exists: $file" }
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ("streamsnap-release-" + [Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($stage) | Out-Null
$hostBuild = Join-Path $stage 'host'
$setupBuild = Join-Path $stage 'setup'
$nuget = Join-Path $PSScriptRoot 'host\NuGet.Config'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

if (!$ChromeOnly) {
    dotnet build (Join-Path $PSScriptRoot 'host\StreamSnapHost.csproj') -c Release -o $hostBuild --configfile $nuget @storeBuild
    if ($LASTEXITCODE) { throw 'Host build failed' }
    dotnet publish (Join-Path $PSScriptRoot 'setup\StreamSnapSetup.csproj') -c Release -r win-x64 -p:PublishSelfContained=false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:DebugType=None -o $setupBuild --configfile $nuget @storeBuild
    if ($LASTEXITCODE) { throw 'Setup build failed' }
}

$extension = @('blob-page.html','blob-page.js','icons/icon128.png','icons/icon16.png','icons/icon32.png','icons/icon48.png',
    'manifest.json','native.js','options.css','options.html','options.js','popup.html','popup.js','standalone.js','video.js','worker.js','zaiko-frame.js')
$extensionMap = @{}
foreach ($file in $extension) { $extensionMap[$file] = Join-Path (Join-Path $PSScriptRoot 'extension') $file }
$hostMap = @{ 'StreamSnapSetup.exe' = (Join-Path $setupBuild 'StreamSnapSetup.exe'); 'README.md' = (Join-Path $PSScriptRoot 'windows-host-readme.md') }
foreach ($file in @('StreamSnapHost.exe','StreamSnapHost.dll','StreamSnapHost.deps.json','StreamSnapHost.runtimeconfig.json')) {
    $hostMap["dist/host/$file"] = Join-Path $hostBuild $file
}
if ($signing) {
    foreach ($key in @('StreamSnapSetup.exe','dist/host/StreamSnapHost.exe','dist/host/StreamSnapHost.dll')) {
        $binary = $hostMap[$key]
        & $SignTool sign /sha1 $SigningThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $binary
        if ($LASTEXITCODE -ne 0) { throw "Signing failed: $key" }
        & $SignTool verify /pa /tw $binary
        if ($LASTEXITCODE -ne 0) { throw "Signature verification failed: $key" }
        $signature = Get-AuthenticodeSignature -LiteralPath $binary
        if ($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate -or
            $signature.SignerCertificate.Thumbprint -ne $SigningThumbprint) { throw "Unverified signature or timestamp: $key" }
    }
}
function New-CheckedZip([string]$Path, [hashtable]$Files) {
    $zip = [IO.Compression.ZipFile]::Open($Path,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entry in ($Files.Keys | Sort-Object)) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$Files[$entry],$entry) | Out-Null
        }
    } finally { $zip.Dispose() }
    $zip = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        if ($zip.Entries.Count -ne $Files.Count) { throw 'Unexpected ZIP file count' }
        foreach ($entry in $zip.Entries) {
            if (!$Files.ContainsKey($entry.FullName)) { throw "Unexpected file: $($entry.FullName)" }
            $stream = $entry.Open()
            try {
                if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $Files[$entry.FullName]).Hash) {
                    throw "Content mismatch: $($entry.FullName)"
                }
            } finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
}
$archives = @()
if (!$WindowsOnly) {
    $extensionZip = Join-Path $stage ($extensionName + '.zip')
    New-CheckedZip $extensionZip $extensionMap
    $archives += $extensionZip
}
if (!$ChromeOnly) {
    $hostZip = Join-Path $stage ($hostName + '.zip')
    New-CheckedZip $hostZip $hostMap
    $archives += $hostZip
}
foreach ($source in $archives) {
    $name = [IO.Path]::GetFileName($source)
    $dest = Join-Path $OutputFolder $name
    [IO.File]::Copy($source,$dest,$false)
    $hash = (Get-FileHash -LiteralPath $dest).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText(($dest + '.sha256'),($hash + '  ' + $name + [Environment]::NewLine))
    "$hash $dest"
}

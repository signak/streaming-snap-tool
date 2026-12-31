[CmdletBinding()]
param(
    [ValidateSet('Build','Draft','BuildAndDraft','Check')][string]$Mode = 'Build',
    [string]$OutputRoot = (Join-Path $PSScriptRoot '..\release'),
    [string]$StoreExtensionId,
    [string]$StoreZip,
    [string]$SignTool,
    [string]$SigningThumbprint,
    [string]$TimestampUrl,
    [string]$Repository = 'signak/streaming-snap-tool',
    [string]$NotesFile,
    [switch]$LocalTest,
    [switch]$Interactive,
    [switch]$Unsigned
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot
$utf8 = [Text.UTF8Encoding]::new($false)
function Read-Json([string]$Path) { Get-Content -LiteralPath $Path -Encoding UTF8 -Raw | ConvertFrom-Json }
function Assert-Version([string]$Version) {
    if ($Version -cnotmatch '\A(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z') { throw "Invalid version: $Version" }
}
function Get-Commit {
    $sha = git -C $root rev-parse --verify HEAD
    if ($LASTEXITCODE -ne 0 -or $sha -cnotmatch '\A[0-9a-f]{40}\z') { throw 'Cannot identify Git HEAD' }
    $sha
}
function Assert-Clean {
    $changes = git -C $root status --porcelain --untracked-files=normal
    if ($LASTEXITCODE -ne 0 -or $changes) { throw '公開候補を作成するには、リリース対象の変更をコミットして作業ツリーをクリーンにしてください。署名なしで動作を試すだけなら、引数なしのメニューで「2」を選んでください。' }
}
function Entry-Hash($Entry) {
    $stream = $Entry.Open()
    try { (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash } finally { $stream.Dispose() }
}
function Assert-SameZipPayload([string]$Built,[string]$Submitted) {
    $a = [IO.Compression.ZipFile]::OpenRead($Built)
    try {
        $b = [IO.Compression.ZipFile]::OpenRead($Submitted)
        try {
            if ($a.Entries.Count -ne $b.Entries.Count) { throw 'The submitted Chrome ZIP has different files' }
            foreach ($entry in $a.Entries) {
                $other = @($b.Entries | Where-Object { $_.FullName -ceq $entry.FullName })
                if ($other.Count -ne 1 -or (Entry-Hash $entry) -ne (Entry-Hash $other[0])) {
                    throw "The submitted Chrome ZIP differs from the source: $($entry.FullName)"
                }
            }
        } finally { $b.Dispose() }
    } finally { $a.Dispose() }
}
function Assert-Checksum([string]$Path) {
    $label = [IO.Path]::GetFileName($Path)
    $hash = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
    $line = (Get-Content -LiteralPath ($Path + '.sha256') -Raw).TrimEnd()
    if ($line -ine "$hash  $label") { throw "Invalid SHA-256 record: $label" }
}
function Assert-ZipSignatures([string]$Path,[string]$Prefix,[string]$Thumbprint) {
    $archive = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        foreach ($name in @('StreamSnapSetup.exe','dist/host/StreamSnapHost.exe','dist/host/StreamSnapHost.dll')) {
            $entries = @($archive.Entries | Where-Object { $_.FullName -ceq "$Prefix$name" })
            if ($entries.Count -ne 1) { throw "Missing or duplicated signed entry: $name" }
            $file = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N') + [IO.Path]::GetExtension($name))
            try {
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entries[0],$file,$false)
                $sig = Get-AuthenticodeSignature -LiteralPath $file
                if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate -or $sig.SignerCertificate.Thumbprint -ne $Thumbprint) {
                    throw "Invalid signature or timestamp in $([IO.Path]::GetFileName($Path)): $name"
                }
            } finally { if ([IO.File]::Exists($file)) { [IO.File]::Delete($file) } }
        }
    } finally { $archive.Dispose() }
}
function Get-Assets([string]$ChromeVersion,[string]$WindowsVersion) {
    Assert-Version $ChromeVersion
    Assert-Version $WindowsVersion
    $pair = if ($ChromeVersion -ceq $WindowsVersion) { $ChromeVersion } else { "chrome-$ChromeVersion-windows-$WindowsVersion" }
    "streaming-snap-tool-$ChromeVersion-chrome-store.zip"
    "windows-host-$WindowsVersion-x64-linked.zip"
    "streaming-snap-tool-$pair-developer-mode-bundle.zip"
}

$version = (Read-Json (Join-Path $root 'release\version.json')).version
Assert-Version $version
$tag = "v$version"
$storeConfig = Join-Path $root 'release\store.json'
$officialId = if (Test-Path -LiteralPath $storeConfig) { (Read-Json $storeConfig).extensionId }
if ($Interactive -or $PSBoundParameters.Count -eq 0) {
    if ($Mode -ne 'Build') { throw '対話メニューはビルド専用です。下書き登録は -Mode Draft を指定してください。' }
    if (!$LocalTest -and !$Unsigned) {
        Write-Host "Streaming Snap Tool $tag"
        Write-Host '  1. 正式配布候補を作成（公式ストアIDとコード署名が必要）'
        Write-Host '  2. ローカル試行（仮ID・署名なし。GitHubには登録不可）'
        Write-Host '  3. 未署名の配布候補を作成（公式ストアIDは必要、コード署名は不要）'
        Write-Host '  0. 終了（Enterでも終了）'
        do {
            $choice = (Read-Host '番号を入力').Trim()
            if ($choice -notin @('','0','1','2','3')) { Write-Host '1、2、3、0のいずれかを入力してください。' }
        } while ($choice -notin @('','0','1','2','3'))
        if ($choice -in @('','0')) { return }
        $LocalTest = $choice -eq '2'
        $Unsigned = $choice -eq '3'
    }
    if (!$LocalTest) {
        if ($officialId -isnot [string] -or $officialId -cnotmatch '\A[a-p]{32}\z') {
            throw 'release/store.json に Developer Dashboard の公式拡張IDを設定してください。'
        }
        if ($StoreExtensionId -and $StoreExtensionId -cne $officialId) {
            throw '-StoreExtensionId が release/store.json の公式拡張IDと一致しません。'
        }
        Write-Host "公式ストアID（release/store.json）: $officialId"
        if (!$Unsigned) {
            if (!$SignTool) { $SignTool = (Read-Host 'signtool.exe のフルパス（空欄で終了）').Trim().Trim('"') }
            if (!$SignTool) { return }
            if (!$SigningThumbprint) { $SigningThumbprint = (Read-Host '署名証明書の拇印（16進数40桁。空欄で終了）').Trim() -replace '\s', '' }
            if (!$SigningThumbprint) { return }
            if (!$TimestampUrl) { $TimestampUrl = (Read-Host 'RFC 3161タイムスタンプURL（空欄で終了）').Trim() }
            if (!$TimestampUrl) { return }
        }
        if (!$StoreZip) { $StoreZip = (Read-Host '登録済みの同じ版のストアZIPのパス（未登録なら空欄）').Trim().Trim('"') }
    }
}
if ($Unsigned -and $LocalTest) { throw '-Unsigned と -LocalTest は同時に指定できません。' }
if ($Unsigned -and ($SignTool -or $SigningThumbprint -or $TimestampUrl)) {
    throw '-Unsigned では署名用の引数は指定できません。'
}
$register = $Mode -in @('Draft','BuildAndDraft')
$build = $Mode -in @('Build','BuildAndDraft')
if ($LocalTest -and $register) { throw 'A local test set cannot be registered on GitHub' }
if ($register -and $Repository -cnotmatch '\A[A-Za-z0-9-]+/[A-Za-z0-9_.-]+\z') { throw 'Repository must be owner/name on github.com' }
$folder = Join-Path ($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputRoot)) $(if ($LocalTest) { "$tag-local" } elseif ($Unsigned) { "$tag-unsigned" } else { $tag })
$metadataPath = Join-Path $folder 'build.json'
if (!$LocalTest) {
    if ($officialId -isnot [string] -or $officialId -cnotmatch '\A[a-p]{32}\z') {
        throw 'release/store.json に Developer Dashboard の公式拡張IDを設定してください。'
    }
    if ($StoreExtensionId -and $StoreExtensionId -cne $officialId) {
        throw '-StoreExtensionId が release/store.json の公式拡張IDと一致しません。'
    }
    $StoreExtensionId = $officialId
}
if ($build) {
    if ($LocalTest -and !$StoreExtensionId) { $StoreExtensionId = 'a' * 32 }
    if ($LocalTest -and $StoreExtensionId -ceq $officialId) {
        throw '-LocalTest では公式IDを使用しないでください。引数を省略すると仮IDを使います。'
    }
    if ($StoreExtensionId -cnotmatch '\A[a-p]{32}\z') {
        throw '-LocalTest の拡張IDは a～p の小文字32文字にしてください。'
    }
    $sign = @{}
    if (!$LocalTest -and !$Unsigned) {
        if (!$SignTool -or $SigningThumbprint -notmatch '\A[0-9a-fA-F]{40}\z' -or $TimestampUrl -notmatch '\Ahttps?://\S+\z') {
            throw '正式配布候補の作成には、SignTool、署名証明書の拇印（16進数40桁）、RFC 3161タイムスタンプURLが必要です。'
        }
        $sign = @{ SignTool=$SignTool; SigningThumbprint=$SigningThumbprint; TimestampUrl=$TimestampUrl }
    }
    if (!$LocalTest) { Assert-Clean }
    $commit = Get-Commit
    if (Test-Path -LiteralPath $folder) { throw "Output already exists: $folder. Choose a different -OutputRoot" }
    $extensionVersion = (Read-Json (Join-Path $PSScriptRoot 'extension\manifest.json')).version
    [xml]$hostProject = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'host\StreamSnapHost.csproj') -Raw
    $windowsVersion = $hostProject.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    $names = @(Get-Assets $extensionVersion $windowsVersion)
    $stage = Join-Path ([IO.Path]::GetTempPath()) ('streamsnap-set-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($stage)
    $componentBuilder = Join-Path $PSScriptRoot 'Build-Release.ps1'
    & $componentBuilder -ChromeOnly -OutputFolder $stage
    if ($StoreZip) {
        $submitted = (Resolve-Path -LiteralPath $StoreZip).Path
        $built = Join-Path $stage $names[0]
        Assert-SameZipPayload $built $submitted
        [IO.File]::Copy($submitted,$built,$true)
        $sha = (Get-FileHash -LiteralPath $built -Algorithm SHA256).Hash.ToLowerInvariant()
        [IO.File]::WriteAllText(($built + '.sha256'),"$sha  $($names[0])" + [Environment]::NewLine,$utf8)
    }
    & $componentBuilder -WindowsOnly -OutputFolder $stage -StoreExtensionId $StoreExtensionId @sign
    & $componentBuilder -WindowsOnly -OutputFolder $stage @sign
    & (Join-Path $PSScriptRoot 'Build-DeveloperBundle.ps1') -InputFolder $stage
    $linked = "streaming-snap-tool-$windowsVersion-windows-host-x64-store-linked.zip"
    $sources = @($names[0],$linked,$names[2])
    foreach ($source in $sources) { Assert-Checksum (Join-Path $stage $source) }
    if (!$LocalTest) {
        Assert-Clean
        if ((Get-Commit) -cne $commit) { throw 'HEAD changed while building' }
    }
    [void][IO.Directory]::CreateDirectory($folder)
    for ($i=0; $i -lt $names.Count; $i++) {
        $dest = Join-Path $folder $names[$i]
        [IO.File]::Copy((Join-Path $stage $sources[$i]),$dest,$false)
        $hash = (Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant()
        [IO.File]::WriteAllText(($dest + '.sha256'),"$hash  $($names[$i])" + [Environment]::NewLine,$utf8)
    }
    $metadata = [ordered]@{
        ReleaseTag=$tag; ChromeVersion=$extensionVersion; WindowsVersion=$windowsVersion
        Commit=$commit; StoreExtensionId=$StoreExtensionId; LocalTest=[bool]$LocalTest; Unsigned=[bool]$Unsigned
        SigningThumbprint=$(if (!$LocalTest -and !$Unsigned) { $SigningThumbprint.ToUpperInvariant() } else { $null })
    }
    [IO.File]::WriteAllText($metadataPath,($metadata | ConvertTo-Json) + [Environment]::NewLine,$utf8)
}

$metadata = Read-Json $metadataPath
if ($metadata.ReleaseTag -cne $tag -or $metadata.LocalTest -ne [bool]$LocalTest -or [bool]$metadata.Unsigned -ne [bool]$Unsigned -or
    $metadata.StoreExtensionId -cnotmatch '\A[a-p]{32}\z' -or $metadata.Commit -cnotmatch '\A[0-9a-f]{40}\z') {
    throw 'Release metadata does not match the requested set'
}
if (!$LocalTest -and $metadata.StoreExtensionId -cne $officialId) {
    throw '配布ZIPの拡張IDが release/store.json と異なります。正しいIDで再ビルドしてください。'
}
$names = @(Get-Assets $metadata.ChromeVersion $metadata.WindowsVersion)
$assets = @()
foreach ($name in $names) {
    $path = Join-Path $folder $name
    Assert-Checksum $path
    $assets += @($path,($path + '.sha256'))
}
if (!$LocalTest -and !$Unsigned) {
    if ($metadata.SigningThumbprint -cnotmatch '\A[0-9A-F]{40}\z') { throw 'Missing signing metadata' }
    Assert-ZipSignatures $assets[2] '' $metadata.SigningThumbprint
    Assert-ZipSignatures $assets[4] 'windows-host/' $metadata.SigningThumbprint
}
"Verified 3 ZIPs and 3 checksums: $folder"
if ($Unsigned) { Write-Host 'Windowsは未署名です。SHA-256の照合は発行元の署名検証ではありません。' }
if (!$register) { return }

Assert-Clean
$commit = Get-Commit
if ($metadata.Commit -cne $commit) { throw 'Current HEAD differs from the build commit' }
$gh = (Get-Command gh -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$remoteSha = & $gh api --hostname github.com "repos/$Repository/commits/$commit" --jq '.sha'
if ($LASTEXITCODE -ne 0 -or $remoteSha -cne $commit) { throw 'Build commit is not available on the target GitHub repository' }
$tagFilter = '.[] | select(.name == "' + $tag + '") | .commit.sha'
$remoteTag = & $gh api --hostname github.com --paginate "repos/$Repository/tags?per_page=100" --jq $tagFilter
if ($LASTEXITCODE -ne 0 -or ($remoteTag -and $remoteTag -cne $commit)) { throw 'Cannot confirm the remote tag or it points at another commit' }
$releaseFilter = '.[] | select(.tag_name == "' + $tag + '") | .html_url'
$existing = & $gh api --hostname github.com --paginate "repos/$Repository/releases?per_page=100" --jq $releaseFilter
if ($LASTEXITCODE -ne 0) { throw 'Cannot check whether the release already exists' }
if ($existing) { throw "Release already exists. Nothing overwritten: $existing" }
$notes = if ($NotesFile) {
    Get-Content -LiteralPath (Resolve-Path -LiteralPath $NotesFile).Path -Encoding UTF8 -Raw
} else {
    "Chrome $($metadata.ChromeVersion) / Windows $($metadata.WindowsVersion). See README.md for installation."
}
if ($Unsigned) {
    $warning = 'Windows連携ツール単体とDevバンドル内のWindows実行ファイルは未署名です。SmartScreenや組織の設定により警告が出たり実行できない場合があります。保護機能を無効にせず、実行できない環境ではChrome拡張単体をご利用ください。SHA-256は発行元の署名ではありません。'
    $notes = $warning + [Environment]::NewLine + [Environment]::NewLine + $notes
}
$notesPath = Join-Path ([IO.Path]::GetTempPath()) ('streamsnap-notes-' + [Guid]::NewGuid().ToString('N') + '.md')
try {
    [IO.File]::WriteAllText($notesPath,$notes,$utf8)
    & $gh release create $tag @assets --repo "github.com/$Repository" --target $commit --title "Streaming Snap Tool $tag" --draft --notes-file $notesPath
    if ($LASTEXITCODE -ne 0) { throw 'GitHub draft creation failed. Check the Releases page before retrying.' }
} finally { if ([IO.File]::Exists($notesPath)) { [IO.File]::Delete($notesPath) } }

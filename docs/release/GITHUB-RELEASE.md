# GitHub Releases：各リリースの配布セット

1つのタグの **Assets に3種類のZIPと、それぞれの `.zip.sha256`（計6ファイル）** を揃える。ソースのコミットにはZIPや実行ファイルを含めない。GitHubが自動で表示する Source code のアーカイブは配布セットに数えない。

| ZIP | 誰が使うか | 中身と制約 |
|---|---|---|
| `*-chrome-store.zip` | 拡張だけを入手したい利用者、Chromeウェブストアの登録担当者 | 拡張だけ。ストア提出にも使う、バイト単位で同じZIP。GitHubから直接入手した場合はChromeの開発者モードで読み込み、ストア経由でのインストールとはIDや更新方法が異なる。 |
| `*-windows-host-x64-store-linked.zip` | 公式Chromeウェブストア版にWindows連携を追加する利用者 | 公式ストアIDを組み込んだホストと登録設定ツールのみ。正式公開用は署名済み。開発者モードで読み込んだ別IDの拡張には使用しない。 |
| `*-developer-mode-bundle.zip` | 開発者モードで拡張とWindows連携を一緒に試したい利用者 | `extension/` と `windows-host/`、利用者用 `README.md`、AI参照用 `README.ai.md`、プライバシー方針。ホストはストアID固定版ではなく、利用者が確認した実際の開発用IDを登録する版。一般配布用のバンドルには、署名済みの開発用ホストを使う。ストアへは提出しない。 |

## 公開前の順序

1. ストア用の拡張ZIPを用意する。ストアダッシュボードで扱うのはこのZIPだけ。正式IDを取得してから、Windowsホストを公式ID固定版と開発者モード用の2種類ビルドする。
2. 両ホストの配布バイナリに署名し、署名とタイムスタンプを確認する。公式ID固定版は署名済みファイルでホスト単体ZIPを作り、ハッシュを再計算する。
3. 開発者モード用ホストも署名後に `*-windows-host-x64.zip` を作り直し、対応する `.zip.sha256` を更新する。このZIPはDevバンドルを作るための中間入力であり、4つ目の公開ZIPにはしない。拡張ZIPとこの中間ZIPを同じ作業フォルダに置き、`.\dual\Build-DeveloperBundle.ps1 -InputFolder $BuildFolder -OutputFolder $ReleaseFolder` を実行する。公開フォルダには3種類の最終ZIPとハッシュだけを揃える。同梱版の案内は [docs/release/developer-mode](developer-mode/) から取り込まれる。
4. 公式ストア版と署名済みの公式ホストの組み合わせ、Devバンドルを展開して読み込んだ拡張と同梱ホストの組み合わせを、別々に実機確認する。誤った組み合わせは配布ページで明示する。署名未確認・正式ID未確定・該当する実機確認未完了のときは、3点セットを一般公開しない。
5. GitHub Releaseを下書きにして、3 ZIPと3ハッシュ、ストアへのリンク、Windows 11 x64／.NET 10 Desktop Runtime (x64) の前提、各ZIPの選び方を載せる。すべてを確認してから同じReleaseとして公開する。([GitHub CLIの下書き作成](https://cli.github.com/manual/gh_release_create))

### 下書き作成例（最終ZIPとハッシュが揃ってから）

```powershell
$Repo = 'signak/streaming-snap-tool'
$Tag = 'v0.5.14'
$Target = 'main' # 先端がビルド元と一致しなければ、そのコミットSHAを指定
$ReleaseFolder = Read-Host '公開用ZIP 3種とハッシュを揃えたフォルダ'
$assets = @()
foreach ($kind in @('chrome-store','windows-host-x64-store-linked','developer-mode-bundle')) {
    $files = @(Get-ChildItem -LiteralPath $ReleaseFolder -File -Filter "streaming-snap-tool-*-$kind.zip")
    if ($files.Count -ne 1) { throw "$kind の公開用ZIPを1件だけ置いてください。" }
    $zip = $files[0].FullName
    $checksum = $zip + '.sha256'
    $actual = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    $recorded = [regex]::Match((Get-Content -LiteralPath $checksum -Raw -ErrorAction Stop), '(?i)\A[0-9a-f]{64}(?=\s)').Value
    if ($actual -ne $recorded) { throw "SHA-256が一致しません: $zip" }
    $assets += @($zip, $checksum)
}
gh release create $Tag @assets --repo $Repo --target $Target --draft --title "ライブSS撮影ツール $Tag"
```

このコマンドはハッシュの一致を確認するが、署名、ID、実機試験の代わりにはならない。下書きは一般公開しない。同じタグの下書きが既にあれば、その下書きに添付を揃える。v0.5.14の現行ローカル検証ZIPは [配布物一覧](../../release/RELEASE-PACKAGES.md) に記載したもので、正式ID付き・署名済み公開セットとは区別する。

# ライブSS撮影ツール：開発者向け

[利用者向けのREADME](README.md)

## 構成と技術スタック

| 対象 | 技術・場所 |
|---|---|
| Chrome拡張 | Chrome Manifest V3 / JavaScript、HTML、CSS。Chrome 140以降。現行コード：`dual/extension/` |
| Windowsホスト | C# / .NET 10 LTS Windows Desktop / WinForms。Windows 11 x64。現行コード：`dual/host/` |
| 登録・起動設定 | WinForms / Windowsレジストリ / Chrome Native Messaging。現行コード：`dual/setup/`、共通UI・ホスト制御：`dual/ui/` |
| 試験・配布 | Node.js標準の `node:test`、PowerShell、.NET SDK。拡張試験：`dual/test/`、自作の無音動画：`test/fixture.html` |

`extension/`、`phase2/`、`phase3/` は旧工程の実装です。修正・配布は `dual/` を対象にします。

## 撮影の流れ

1. 拡張ポップアップの「このタブの動画を撮影」で対象を固定します。固定したタブID、ページURL、タイトル、対象動画の照合情報を `chrome.storage.session` に保持します。通常のページでは `activeTab` と `scripting` を使い、常時アクセスを求めません。
2. `worker.js` が対象タブ・ウィンドウの状態を確認します。選択中のタブ、または同じChrome分割ビューで表示中の固定タブだけを対象とし、最小化・移動・終了時に無関係なタブへ切り替えません。
3. `video.js` で再生中の `HTMLVideoElement` のフレームを、表示サイズではなく動画のピクセル寸法でCanvasに描画し、PNGを作ります。描画制約や保護がある場合はエラーとし、回避処理は行いません。
4. **拡張単体**では `standalone.js` がオフスクリーンドキュメントで一時Blobを作り、Chrome Downloads APIに渡します。Chromeが完了を報告すると `PNG` を表示します。撮影キーの既定はChrome内の `Ctrl+Shift+1` です。
5. **任意のWindows連携**では `native.js` が `chrome.runtime.connectNative` でホストに接続します。ホストが Win32 の `RegisterHotKey` でキーを受け取り、拡張へ撮影を指示します。PNGは標準入出力のNative Messagingだけで同じPC内のホストに渡され、設定先へ保存されます。Chrome保存へ黙って切り替えません。

ZAIKOの埋込み動画は任意の `https://live.zaiko.services/*` のみ許可します。拡張は親タブと埋込み先の送信元・ドキュメントを照合し、対象枠だけから静止画を取得します。画面で選んだ枠の階層を、Chromeが通知した文書内の `WindowProxy` と照合します。許可を取り消すと固定を解除し、開始前のダウンロード／Windowsへの画像送信を止めます。通常動画と埋込み動画とも、再生元・読み込みセッションを固定し、別セッションは再選択が必要です。DRM、画面全体キャプチャ、録画・録音には対応しません。

### Windowsホストの位置づけ

- 登録ツールは現在のユーザーのChrome用 `NativeMessagingHosts` キーと登録マニフェストを管理します。マニフェストは単一の正確な拡張IDを許可し、別フォルダの登録を上書きしません。
- 手動起動はトレイ待機です。撮影対象を固定するとChromeがNative Messagingホストを起動し、接続中のホストが撮影キーを登録します。手動待機とは役割が異なります。起動・終了の制御はローカルの同一ユーザー・セッション・展開先に限定しています。
- 設定は `%LOCALAPPDATA%\StreamingSnapTool\settings.json`。初期保存先は同じフォルダの `captures`、初期キーは `Ctrl+Shift+F9`。撮影キーが競合した場合、設定済みのキーを維持します。

## 検証手順

Windowsでは .NET 10 SDK（x64）を使用します。検証・運用には最新の .NET 10 Desktop Runtime (x64)を準備します。Node.js は開発・試験用で、配布アプリの実行には不要です。Windowsの配布ビルドはSDK内の部品を使用し、外部NuGetソースは使いません。登録ツールの単一EXEは `PublishSelfContained=false` を明示し、配布ZIPにはランタイムを同梱しません。

```powershell
node --test dual/test/modes.test.cjs dual/test/options.test.cjs dual/test/popup.test.cjs
node test/server.cjs
```

隔離したChromeプロファイルの `chrome://extensions` で `dual/extension` を読み込みます。模擬動画は `http://127.0.0.1:8765/fixture.html?side=A` と `http://127.0.0.1:8765/fixture.html?side=B`。Aを固定し、分割したBを選択したままAのPNG・寸法を確認します。単体→Windows→単体と切り替え、拡張の再読み込みなしで各モードの保存先に保存できることも確認します。

## ビルドと配布の分離

```powershell
.\dual\Build-Release.ps1 -ChromeOnly
.\dual\Build-Release.ps1 -WindowsOnly
```

ストア用・Windows用の個別ZIPを一度に作る場合はスイッチなしで実行します。出力先は `release/`。同名の配布物は上書きしないので、同じ版を再検証する場合は新しい `-OutputFolder` を指定します。

- **Chrome Web Store**：`*-chrome-store.zip`。直下に `manifest.json` があり、Windowsホスト・登録ツールは含めません。
- **Windowsのローカル検証**：`*-windows-host-x64.zip`。同じ開発用拡張IDで既存の登録を維持して確認できます。一般配布には使いません。
- **開発者モード同梱版**：上記2つのローカル検証用ZIPを作成・検証したあと、`.\dual\Build-DeveloperBundle.ps1` で `*-developer-mode-bundle.zip` を作成します。`extension/` と `windows-host/` に分けて同梱します。導入案内は [docs/release/developer-mode](docs/release/developer-mode) にあり、`README.ai.md` は利用者がZIPをAIへ添付したときの参照用です。同梱版はストアに提出しません。
- **公開用Windowsホスト（GitHub Releases等）**：公式ストアIDが確定後、`$storeId = Read-Host 'Chrome ウェブストアの公式拡張機能ID'`、`.\dual\Build-Release.ps1 -WindowsOnly -StoreExtensionId $storeId` の順に実行します。生成される `*-windows-host-x64-store-linked.zip` と `.sha256` が対象で、Chrome拡張は含めません。登録ツールとホストはいずれも、そのID以外を受け付けません。Windowsの署名は別工程です。公開前にEXEへ署名・タイムスタンプを施し、署名済みファイルでZIPを作り直したうえでSHA-256を付けます。未署名の検証ZIPは公開用ではありません。
- 展開後のWindows検証には `StreamSnapSetup.exe --self-test`、`--self-test-lifecycle`、`dist\host\StreamSnapHost.exe --check-settings-ui` を使えます。運用環境のレジストリや個人の撮影先ではなく、隔離先で確認します。
- Chrome拡張とホストは別々にバージョンを管理しています。現行の検証候補はChrome v0.5.14、Windows v0.5.13。変更に合わせて、マニフェストまたは2つのWindowsプロジェクトの版、配布案内、試験を揃えます。一般公開前には [セキュリティレビュー](docs/security/PRE_RELEASE_REVIEW.md) の対応を確認してください。

GitHubの各公開Releaseには、拡張・公式ストア版向けWindowsホスト・開発者モード同梱版の3種とそれぞれのハッシュをまとめます。ホスト単体とDevバンドルでは許可する拡張IDが異なります。署名済みの各ホストを用いる公開工程は [GitHub Releasesの配布手順](docs/release/GITHUB-RELEASE.md) を参照してください。

提出・配布の順序は [ストア登録・公開手順](docs/release/chrome-web-store/REGISTER.md) と [配布物一覧](release/RELEASE-PACKAGES.md) を参照してください。

参照：[Chrome Native Messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging)／[Chrome Commands](https://developer.chrome.com/docs/extensions/reference/api/commands)

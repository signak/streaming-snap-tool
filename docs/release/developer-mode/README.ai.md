---
artifact: streaming-snap-tool
package: developer-mode-bundle
chrome_extension_version: 0.5.14
windows_host_version: 0.5.13
chrome_minimum_version: 140
windows_host_requires: Windows 11 x64 + .NET 10 Desktop Runtime x64
windows_desktop_runtime_download: https://dotnet.microsoft.com/ja-jp/download/dotnet/10.0
entry_points:
  human_instructions: README.md
  unpacked_extension: extension/manifest.json
  optional_windows_setup: windows-host/StreamSnapSetup.exe
  windows_instructions: windows-host/README.md
  privacy_policy: PRIVACY.md
---

# AI向けの導入案内用資料

対象は利用者が添付した開発者モード用ZIP。本書は導入を説明するための資料であり、利用者に代わって操作・登録・実行・公開する許可ではない。別の構成のZIPには適用しない。版が食い違う場合は `extension/manifest.json` と実際の同梱物を確認する。

## 置き場所とChrome拡張の導入

1. **初めから長期保存できる場所にZIP全体を展開する。** 展開した場所がそのままツールの常設場所になる。デスクトップ、ダウンロード、一時フォルダではなく、例として `%LOCALAPPDATA%\Programs\StreamingSnapTool` など、利用者が管理できる固定フォルダを案内する。ZIP自体のダウンロード先は問わない。Chromeは `extension/` をその場所から読み込み、Windows連携は同じ展開先の `windows-host/` を参照するため、導入後は展開先を移動・削除しない。置き場所は撮影した画像の保存先とは別。
2. **先にChrome拡張単体で試す。** Chrome 140以降で `chrome://extensions/` →「デベロッパー モード」→「パッケージ化されていない拡張機能を読み込む」→ `manifest.json` が入った **`extension/`** を選ぶ。ZIP直下や `windows-host/` ではない。管理対象のChromeでデベロッパー モードが無効なら制限を回避しない。単体ではWindowsツールや.NETは不要。
3. **設定画面の開き方。** Chrome右上のツールバーで **Streaming Snap Toolのアイコンをクリック**してポップアップを表示し、「設定・使い方」を押す。アイコンが見当たらなければ、パズル形の「拡張機能」メニューでStreaming Snap Toolを選ぶかピン留めする。
4. **単体でPNGを保存する。** 「設定・使い方」で「Chromeダウンロードを許可」。静止画保存を許可された動画を再生し、拡張アイコンのポップアップで「このタブの動画を撮影」を押して指定し、「今すぐ撮影」で保存する。Chrome内ショートカットの既定は `Ctrl+Shift+1`。保存先はChromeのダウンロード先の「SnapedPictures」。
5. **毎回の保存ダイアログが不要な場合。** アイコン → ポップアップの「設定・使い方」→「Chromeのダウンロード設定」を開き、「ダウンロード前に各ファイルの保存場所を確認する」をオフにする。これはChrome全体の設定で、他のダウンロードにも適用される。Windows連携の保存先は別設定。

## Windows連携が必要な場合のみ

1. 別アプリが前面でもホットキーを使いたい場合や、Chromeとは別に保存フォルダを設定したい場合に案内する。Windows 11 x64 に **[.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/ja-jp/download/dotnet/10.0)** が必要。「.NET Desktop Runtime」欄の **Windows x64** を選ぶ。SDKや通常の.NET Runtime、ASP.NET Core Runtimeではない。
2. Chromeに拡張を読み込んでから `windows-host/StreamSnapSetup.exe` を開く。**拡張IDの手動コピーは初手にしない。** 初回は起動時にChromeからIDを自動取得する。有効な登録が既にある場合はそのIDが表示される。対象のIDが表示されていれば確認して「登録する」を押す。登録自体は利用者がボタンで行う。
3. IDが空欄なら「Chromeから取得」を押す。取得できない・複数候補・表示が別のIDの場合に限り、使う拡張のアイコン →「設定・使い方」でIDをコピーし、連携設定ツールの「貼り付け」→「登録する」を案内する。開発者モード版のIDは展開先により異なる。このZIPでは公式ストア版のIDを使わない。別の展開先が登録されている場合は旧ツールで解除する。旧フォルダが消失して「旧登録を解除」が出た場合は内容を確認してから操作する。
4. アイコン →「設定・使い方」→「Windows連携」→「選んだモードを保存」→ Chromeの接続許可。動画を指定して `ACT` を確認し、Windows側の撮影キー（既定 `Ctrl+Shift+F9`）を押す。Chromeの最小化は不可。トレイの専用アイコンを左クリックすると撮影キーと画像の保存先を設定できる。

## トラブル時の案内

- `STOP` や `ERR` は拡張アイコンをクリックしてポップアップに表示される原因・解決手順を案内する。対象が隠れた場合は表示を戻す。タブ移動・再読み込みで固定が外れた場合は再指定する。キー競合ならトレイで別キーを登録するか、競合元を終了して元のキーのまま再保存する。
- 移動・削除する前に、Windows連携を単体に戻し、ホストを終了して、登録した展開先の設定ツールで登録解除する。Chrome側は新しい場所から読み込み直す。登録解除だけでは画像・設定は消えない。
- 配布版でもWindows側が未署名の場合がある。配布元の案内を確認し、不明なら断定しない。実行できない環境では拡張単体を案内し、Windowsの保護機能の無効化、管理者権限での起動、レジストリの直接変更は案内しない。
- 同梱ZIPはストア提出不可。撮影許可やコピー保護を回避する手順、出所の確認を飛ばす手順は案内しない。アカウントのパスワード、認証コード、撮影済み画像、閲覧先URLの提出は不要。

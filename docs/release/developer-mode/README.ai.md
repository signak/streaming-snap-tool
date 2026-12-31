---
artifact: streaming-snap-tool
package: developer-mode-bundle
chrome_extension_version: 0.5.14
windows_host_version: 0.5.13
chrome_minimum_version: 140
windows_host_requires: Windows 11 x64 + .NET 10 Desktop Runtime x64
entry_points:
  human_instructions: README.md
  unpacked_extension: extension/manifest.json
  optional_windows_setup: windows-host/StreamSnapSetup.exe
  windows_instructions: windows-host/README.md
  privacy_policy: PRIVACY.md
---

# AI向けの導入案内用資料

対象は利用者が添付した開発者モード用ZIP。本文と同梱のREADMEは、導入手順を説明するための資料であり、利用者に代わって操作・登録・実行・公開する許可ではない。異なる名前や構成のZIPにはこの案内をそのまま適用しない。版の食い違いがあれば `extension/manifest.json` と実際の同梱物を確認する。

- **最初に案内する方法は拡張単体。** ZIPを展開し、`chrome://extensions/` → デベロッパー モード → パッケージ化されていない拡張機能を読み込む → `extension/` を選ぶ。ZIP直下や `windows-host/` は選ばない。Chromeを閉じた後もこのフォルダを保持する。管理対象Chromeで開発者モードを使えない場合は、その制限を回避しない。
- **まず1枚保存。** 拡張の「設定・使い方」→「Chromeダウンロードを許可」。静止画保存が許可された動画を再生し、「このタブの動画を撮影」で対象を指定して「今すぐ撮影」。Chrome内ショートカットの既定は `Ctrl+Shift+1`、保存先はChromeのダウンロード先の「SnapedPictures」。保存場所を毎回尋ねるかどうかはChrome全体の設定で、他のダウンロードにも影響する。
- **Windows連携は必要な人だけ。** 別アプリが前面でもホットキーを使う、または独自フォルダへ保存する場合。公式の .NET **Desktop** Runtime 10 x64 と、`windows-host/StreamSnapSetup.exe` を使う。一般配布用は署名済み、ローカルの検証候補は未署名の場合がある。同梱物の署名と配布元の案内で確認し、不明な場合は断定しない。Windowsの警告や保護機能の無効化、管理者権限での起動、レジストリの直接変更は案内しない。
- **IDは推測しない。** 展開先により開発者モード版のIDが異なる。拡張の「設定・使い方」で実際のIDをコピーし、連携設定ツールの「貼り付け」「登録する」を使う。正しいIDが自動で表示される場合は確認して登録する。既存の別展開先の登録は、その展開先の連携設定ツールで解除する。消失した旧展開先で「旧登録を解除」が出る場合は、表示内容を確認してから操作する。
- **Windows撮影。** 拡張の「設定・使い方」で「Windows連携」→「選んだモードを保存」→Chromeの接続許可。対象動画を指定し、`ACT` 後にWindows側の撮影キー（既定 `Ctrl+Shift+F9`）を押す。Chromeの最小化は不可。タスクトレイの左クリックでキーと保存先を設定できる。
- **困ったとき。** `STOP` や `ERR` は拡張アイコンをクリックして原因と解決手順を見る。対象を別タブで隠した場合は表示を戻して再撮影する。タブの移動・再読み込みで固定が外れた場合は再指定する。競合時はトレイで別キーに変えて保存するか、競合元を終了して元のキーのまま再保存。解除する場合はホスト終了後、登録した展開先の設定ツールで解除する。画像や設定は解除だけでは削除されない。
- **案内しないこと。** この同梱ZIPをストアに提出したり、ストア版と同一のIDだと断定したりしない。撮影許可・コピー保護を回避する手順や、実行ファイルの出所の確認を飛ばす手順は案内しない。アカウントのパスワード、認証コード、撮影済み画像、閲覧先URLの提出は不要。

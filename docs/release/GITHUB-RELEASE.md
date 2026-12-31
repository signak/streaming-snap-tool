# GitHub Releases：配布3種の作成と下書き登録

## バージョンの管理

- **リリースは Ver.1.0.0 から開始**。現在のGitHubタグは `v1.0.1`（導入ガイドの更新）。拡張とWindowsツールの版は変更していない。次回以降は配布内容に応じて [release/version.json](../../release/version.json) の `version` を更新する。
- Chrome拡張（現在 `0.5.14`）とWindowsホスト・連携設定ツール（現在 `0.5.13`）にはそれぞれのバージョンを使う。タグに合わせて書き換えない。ZIPの名前には、実際に収録したコンポーネントのバージョンを残す。
- GitHub ReleaseのAssetsは以下3 ZIPとそれぞれの `.zip.sha256` の計6件。`build.json` とGitHubが自動生成するSource codeは配布ファイルに含めない。

| ZIP | 用途 |
|---|---|
| `streaming-snap-tool-0.5.14-chrome-store.zip` | 拡張のみ。ChromeウェブストアにはこのZIPだけをアップロードする。 |
| `windows-host-0.5.13-x64-linked.zip` | Windows連携ツールのみ。正式ストアID固定。ストア版の拡張と使う。 |
| `streaming-snap-tool-chrome-0.5.14-windows-0.5.13-developer-mode-bundle.zip` | 拡張、ストアID非固定のWindowsホスト、利用者・AI向け導入手順。Chrome開発者モード用。 |

## まず未署名で配布する場合

Windows x64、PowerShell 7、.NET 10 SDKが必要。`signtool.exe` や署名証明書は不要。ストア版用ホストには [release/store.json](../../release/store.json) の公式ストアIDを自動で使う。手入力は不要。仮IDで作る `-LocalTest` はGitHub下書きに登録できない。

1. 配布対象をコミットして、作業ツリーをクリーンにする。`.\dual\Release-Distribution.ps1`（`dual` フォルダ内なら `.\Release-Distribution.ps1`）を実行し、日本語メニューで **3：未署名の配布候補** を選ぶ。ストアに登録済みの同じ版がある場合は、アップロードした元ZIPを入力する。
2. `release/v1.0.1-unsigned/` に、拡張単体、公式ID固定のWindows連携ツール、Devバンドルと各SHA-256を出力する。`.\dual\Release-Distribution.ps1 -Mode Check -Unsigned` で再照合できる。実際のストア版とWindows単体ZIPの組み合わせ、およびDevバンドルをそれぞれ実機で確認する。
3. ビルド対象のコミットをGitHubへpushし、`gh auth login` でログインしてから、以下を実行する。下書きには3 ZIPと3ハッシュだけを添付し、リリースノートにWindowsバイナリが未署名であることを自動追記する。既存Releaseは上書きしない。

```powershell
$Repository = 'signak/streaming-snap-tool'
.\dual\Release-Distribution.ps1 -Mode Draft -Unsigned -Repository $Repository
```

引数でビルドする場合は `-Unsigned` を指定する。登録済みの拡張ZIPを使う場合は `-StoreZip $StoreZip` を追加する。`-Mode BuildAndDraft -Unsigned` なら同じスクリプトで連続実行できるが、初回は手順を分けて実機確認する。

**公開はGitHub画面から手動で行う。** 未署名のため警告や実行ブロックが起こり得る。保護機能は無効にせず、実行できない環境ではChrome拡張単体を案内する。SHA-256は発行元を証明しない。未署名を許容したことは、公式IDや実機確認（REL-02）の省略を意味しない。明示的に `-Unsigned` を指定しない経路は引き続き署名必須。


## 署名して配布する場合

### 1. ビルド・署名・ZIP作成

Windows x64でリポジトリルートからPowerShell 7を使用する。.NET 10 SDK、Windows SDKの [SignTool](https://learn.microsoft.com/windows/win32/seccrypto/signtool)、現在のユーザーの個人ストアにあるコード署名証明書と秘密鍵へのアクセス、署名サービス指定のRFC 3161タイムスタンプURLが必要。秘密鍵やPINはスクリプト・リポジトリに置かない。公式ストアIDは release/store.json を使用する。ストア項目そのものを変更する場合のみ、Developer Dashboardで新IDを確認してこのファイルを更新する。

リリースするソースをコミットし、作業ツリーをクリーンにしてから実行する。引数なしで `.\dual\Release-Distribution.ps1`（`dual` フォルダ内なら `.\Release-Distribution.ps1`）を実行すると、日本語メニューが開く。`1` は署名付きの配布候補、`2` はローカル試行、番号3は未署名の配布候補、`0` または Enter で終了。メニューからGitHubへの登録は行わない。以下は引数で指定する場合の手順。

```powershell
$SignTool = Read-Host 'signtool.exe のフルパス'
$Thumbprint = Read-Host '現在のユーザーのコード署名証明書の拇印（40桁、空白なし）'
$Timestamp = Read-Host '署名サービスのRFC 3161タイムスタンプURL'
$StoreZip = Read-Host 'ストアに登録済みの同じ版のZIPのパス（未登録なら空欄）'

$Build = @{
    SignTool = $SignTool
    SigningThumbprint = $Thumbprint
    TimestampUrl = $Timestamp
}
if ($StoreZip) { $Build.StoreZip = $StoreZip }
.\dual\Release-Distribution.ps1 @Build
```

署名を付ける対象は、連携設定ツールEXE・ホストEXE・ホストDLL。公式ID固定版と開発者モード版を別々にビルドし、それぞれ署名とタイムスタンプを確認してから圧縮する。`-StoreZip` 指定時はビルドした拡張と全内容を照合し、一致する登録済みZIPをバイト単位でそのまま使う。不一致なら停止する。

完成品は `release/v1.0.1/` に保存される。既存出力は上書きしない。別の場所で再ビルドする場合は `-OutputRoot` に出力ルートを指定する（末尾にタグのフォルダが作られる）。`-Mode Check` で既存セットのハッシュと署名をオフラインで再確認できる。署名の信頼性確認には、端末の設定により証明書の失効情報取得が必要になることがある。

### 署名前のローカル試行

署名と公式IDが未準備なら、仮IDによる未署名の試行が可能。`-LocalTest` は `release/v1.0.1-local/` に分離し、GitHub下書き登録にも使用できない。仮ID固定の連携ZIPは公式ストア版での動作確認に使わない。

```powershell
.\dual\Release-Distribution.ps1 -LocalTest
.\dual\Release-Distribution.ps1 -Mode Check -LocalTest
```

### 2. GitHub Releaseの下書きを登録

ビルド対象のコミットをGitHubへpushし、`gh auth login` で書込み権限のあるアカウントにログインする。前の手順と同じチェックアウト（ビルド元コミット）で実行する。

```powershell
$Repository = 'signak/streaming-snap-tool'
.\dual\Release-Distribution.ps1 -Mode Draft -Repository $Repository
```

ハッシュ・署名を再確認し、リモートに同じコミットが存在することと、既存タグが別コミットを指していないことを照合する。[GitHub CLIの下書き登録](https://cli.github.com/manual/gh_release_create)で、そのコミットを対象にZIPとハッシュ6件だけを添付する。任意のリリースノートは `-NotesFile` で指定できる。`-Mode BuildAndDraft` は第1・第2手順を連続実行する。既存Releaseには変更を加えない。通信エラー後は途中まで下書きが作られていないか、再実行前にGitHubのReleases画面で確認する。

**一般公開は手動。** 正式ストア版と署名済み公式ホスト、Devバンドルの組み合わせをそれぞれ実機で確認する。REL-02を満たし、下書きの対象コミット・6添付・ストアへのリンク・Windowsの前提条件を見てから公開する。スクリプトはコミット、push、ストア提出、一般公開を行わない。

## 古い公開Releaseを取り下げる

旧版のダウンロードを止めたい場合は、新版の公開と添付ファイルの確認後に、旧Releaseだけを削除する。旧タグは履歴として残し、新版に使い回さない。削除すると旧Releaseの添付ファイルを利用できなくなるが、既にダウンロードされたZIPや利用者の端末にあるファイルは消えない。

```powershell
$Repository = 'signak/streaming-snap-tool'
$OldTag = 'v1.0.0'
gh release view $OldTag --repo $Repository
gh release delete $OldTag --repo $Repository
```

削除前に対象を確認し、必要なら旧添付を控える。`--cleanup-tag` や `--yes` は付けず、確認プロンプトで判断する。[GitHub CLIの削除手順](https://cli.github.com/manual/gh_release_delete)

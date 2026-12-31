# Chrome ウェブストア提出シート（日本語・未提出）

対象：Streaming Snap Tool v0.5.14。Windows ホスト v0.5.13 は別配布です。**未提出・未公開**。一般公開前に、[公開前セキュリティレビュー](../../security/PRE_RELEASE_REVIEW.md)に残る項目とストア版の実機確認を完了してください。

作業順は [初回登録から一般公開まで](REGISTER.md) を参照してください。このシートはダッシュボードへの転記用です。

## ストアの掲載情報

| 入力項目 | 下書き |
|---|---|
| 拡張名（マニフェスト） | Streaming Snap Tool |
| 短い説明（現行マニフェスト） | 再生している動画の任意のフレームをPNGに保存する |
| カテゴリ | ツール |
| 言語 | 日本語 |
| ウェブサイト／サポート | [https://github.com/signak/streaming-snap-tool] |
| プライバシーポリシー URL | [https://github.com/signak/streaming-snap-tool/blob/main/PRIVACY.md] |
| 可視性・配布地域 | 初回は非公開（Private）で指定テスターに絞って確認する案。限定公開（Unlisted）とは異なる。一般公開への切替と配布地域は公開前に決定 |

### 詳細な説明（貼り付け用）

Chromeで再生中の動画から撮りたい場面をPNGで保存します。表示中のウィンドウサイズやコントロールの表示状態に依存せず、映像のフレームを取得してそのまま保存します。

1. 動画を再生し、ツールバーの拡張メニューから「このタブの動画を撮影」を押して、撮影対象を指定します。
2. 「今すぐ撮影」かChrome内の撮影キーで保存します。撮影したPNGはChromeのダウンロード先の「SnapedPictures」フォルダに入ります。

Chrome拡張だけでも動作しますが、Chromeが手前になくてもホットキーによる撮影を行いたい場合は、Windows 11 x64（.NET 10 Desktop Runtimeが必要）で別配布のWindows連携ツールを利用することで実現できます。連携時はWindows側で撮影キーと保存フォルダを設定できます。

なお、撮影は許可された動画でのみ使用してください。
特に撮影対象がYoutubeの有料コンテンツやZAIKOの有料ストリーミング・アーカイブの場合は、権利者の提示した規約等の許す範囲でご利用ください。

録画・録音、コピー保護の解除には対応しません。撮影内容はPC内で処理され、開発者や第三者に一切の情報を送信しません。

この拡張機能を使用することで生じた損害等について、一切の責任を負いかねますのでご了承ください。

## プライバシー欄（審査用）

**単一目的**：利用者が選んだChromeタブの再生中の動画から、明示的な撮影操作ごとに静止画（フレーム）を1枚取得し、利用者のPCにPNGで保存する。

| 権限 | 理由 |
|---|---|
| activeTab | 利用者のアイコン操作で指定したタブに限り、一時的にアクセスして動画フレームを取得するため。 |
| scripting | 現在の動画フレームを取得するコードを対象タブで実行するため。 |
| storage | 設定をローカル保存し、固定タブのタイトル・URL・識別情報や進行中の撮影情報をセッション内で管理するため。 |
| offscreen | PNGの一時Blobをローカルのオフスクリーンドキュメントで作り、Chromeのダウンロードに渡すため。 |
| downloads（任意） | 拡張単体を選んだ利用者がPNGをChromeのダウンロード先へ保存するため。 |
| nativeMessaging（任意） | Windows連携を明示的に選んだ場合、別配布のWindowsツールを経由して次の動作を行わせるため。<br />- 撮影したPNGをChrome拡張からWindowsツールに渡して保存する（同PC内）。<br />- Windows側でホットキーの押下を監視し、押下された場合に拡張に通知する。 |
| https://live.zaiko.services/*（任意） | ユーザーが明示的に有効化した場合、対象タブ内のZAIKO埋込みプレーヤーを撮影するため。このホスト以外のアクセスは追加しない。 |

- **リモートコードの使用：いいえ**。実行コードは拡張ZIPに同梱。別配布のWindowsホストは自動で取得・実行せず、利用者が自分で導入・登録します（連携時のChromeによる起動のみ）。
- **処理するデータ**：ウェブサイトのコンテンツ（動画フレーム）、固定タブのタイトル・ページURL、対象タブ／動画／埋込み枠の照合情報、撮影設定。PNGは利用者指定のローカル保存先へ。タイトル・URLを閲覧履歴として蓄積せず、開発者のサーバーへ送信しません。
- **データ使用の申告**：「外部送信なし」と「データを扱わない」は同じではありません。申請時点の画面に表示されるチェックボックスの定義と方針を照合し、ウェブサイトのコンテンツとURL・タイトルの取り扱いを申告・説明してください。「ウェブ履歴」相当の欄は定義を確認し、現在のタブURL・タイトルのセッション内利用を記載します。アカウント登録・広告・解析・データ販売は行いません。認証情報、支払い情報、位置情報等を機能として収集しません。Limited Use宣誓は公開担当者が現行ポリシーに照らして確認します。

## 審査用テスト手順（貼り付け用の下書き）

ログイン、課金、Windowsホストは不要です。Chrome 140以降で、撮影を許可されたデモ動画を使用します。

1. 公開する自作無音デモページを開き、動画を再生します。提出前にログイン不要のHTTPSデモURLをここへ記載します。
2. 拡張の設定で「Chrome拡張単体」のまま「Chromeダウンロードを許可」を押します。
3. 動画ページの拡張ポップアップで「このタブの動画を撮影」、続いて「今すぐ撮影」を押します。Chromeのダウンロード先の「SnapedPictures」にPNGが保存されます。Chromeの設定によっては保存先の確認が表示されます。
4. ZAIKOとWindows連携は任意で、上記の確認には不要です。Windows連携も確認する場合は、提出前に決めたWindowsホストの配布ページURLとREADMEを案内します。

デモ素材はリポジトリの `test/fixture.html`。製作者のローカル確認は `node test/server.cjs` → `http://127.0.0.1:8765/fixture.html?side=A`。このローカルURLをそのまま審査担当者に渡さないでください。

## アップロードするファイル

| 用途 | ファイル |
|---|---|
| 拡張ZIP | `release/streaming-snap-tool-0.5.14-chrome-store.zip`（ZIP直下に `manifest.json`。EXE、Windowsホスト、登録ツールなし） |
| ストアアイコン | [store-icon-128.png](store-icon-128.png)、128×128のPNG。提出ZIPに含まれる同一画像。外周の透明余白はGoogleのデザイン推奨値（四辺16 px）より少ない。 |
| 必須スクリーンショット | [01-extension-settings-ja.jpg](01-extension-settings-ja.jpg)、1280×800。提出候補 v0.5.14 の日本語設定画面を隔離Chromeで撮影。アカウント・個人データを含まない |
| 任意素材 | 小さいプロモーション画像 440×280、マーキー画像 1400×560、紹介動画。今回の準備対象外 |
| Windows連携の別配布 | [リリーススクリプト](../GITHUB-RELEASE.md)で公式ID固定にして作成する `windows-host-*-linked.zip` と `.sha256` をGitHub Releasesへ。ストアへはアップロードしない |

## 提出前の残作業

- [ ] セキュリティレビューの結果を確認し、公開前の指摘を解消または明示的に受容する。
- [ ] Chromeウェブストアの開発者アカウントとダッシュボードの確認事項を完了する。
- [ ] GitHubの公開範囲・リポジトリ名・問い合わせ先・ライセンス方針を確定する。公開用README、配布ZIP、プライバシー方針の最終版を用意する。
- [ ] 公開したプライバシー方針・問い合わせ先・Windowsホスト配布先・デモ動画の各URLをログアウト状態で確認し、該当する欄に入れる。
- [ ] [Developer Dashboard](https://chrome.google.com/webstore/devconsole) で拡張ZIP、掲載情報、プライバシー、配布設定を入力。公式の項目と提出版を照合してから審査へ提出する。
- [ ] ストア版の公式IDでWindows公開候補をビルドし、未署名の場合はGitHubのリリースノートで明示する。公式版を使い、模擬動画で単体とWindows連携を確認する。

公式資料：[掲載情報](https://developer.chrome.com/docs/webstore/cws-dashboard-listing)／[画像要件](https://developer.chrome.com/docs/webstore/images)／[プライバシー欄](https://developer.chrome.com/docs/webstore/cws-dashboard-privacy)／[ローカル処理とプライバシーポリシー](https://developer.chrome.com/docs/webstore/program-policies/user-data-faq)／[審査用テスト手順](https://developer.chrome.com/docs/webstore/cws-dashboard-test-instructions)／[開発者アカウント](https://developer.chrome.com/docs/webstore/register/)／[GitHub Releasesへのリンク](https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases)

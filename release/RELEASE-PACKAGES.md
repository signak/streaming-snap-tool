# Streaming Snap Tool 拡張 v0.5.14／Windows v0.5.13：配布物一覧

このフォルダはローカルのリリース候補です。Chromeウェブストアへの提出、GitHubへのアップロード・公開は未実施です。

| ZIP | 使う場面 | 同梱物・制限 |
|---|---|---|
| [streaming-snap-tool-0.5.14-chrome-store.zip](streaming-snap-tool-0.5.14-chrome-store.zip) | Chromeウェブストアにアップロードする唯一のZIP。拡張単体でも使える。 | Chrome拡張のみ（17ファイル）。ZIP直下に `manifest.json`。WindowsのEXEなし。同じ拡張が、任意のWindows連携にも対応する。 |
| [streaming-snap-tool-0.5.13-windows-host-x64.zip](streaming-snap-tool-0.5.13-windows-host-x64.zip) | Windows連携だけをローカルで試す。 | ホスト・連携設定ツール・付属文書（6ファイル）。拡張なし。未署名、正式ストアID未組み込み。一般公開用Windowsホストの代替にしない。 |
| [streaming-snap-tool-chrome-0.5.14-windows-0.5.13-developer-mode-bundle.zip](streaming-snap-tool-chrome-0.5.14-windows-0.5.13-developer-mode-bundle.zip) | 利用者がZIPを一つ展開し、Chromeのデベロッパー モードで導入する。 | 上記2つの実体を `extension/` と `windows-host/` に分け、`README.md`・`README.ai.md`・`PRIVACY.md` を追加（計26ファイル）。ストア提出不可。Windowsは任意、未署名のローカル検証用。 |

ZIPごとのSHA-256は同名の `.zip.sha256` に記載。

- Chrome用：`01c769b67cf7a196e6af8ac09097f1c4b0f37dc8df8c75bcda1e4500f1467371`
- Windows用：`08768f6a16e7a97590c3bbb8a08a0ffad1b78a56aab1e33a88c5813c4d800f1d`
- 同梱版：`1cb838ecdf74165d8d0780be03440a032948be125fa2f99d93af1ee3a44cf98f`

同梱版は拡張17ファイルとWindowsホスト6ファイルが個別ZIPとバイト単位で一致。Chrome拡張とDevバンドルのみ再作成し、Windowsホスト v0.5.13 は変更せず収録しました。旧ZIPも保全しています。

## GitHubへの一般配布セット

リリース番号は [version.json](version.json) で独立管理し、初回は v1.0.0、現在の配布版番号は v1.0.1 です。各タグに拡張ZIP・公式ストアID組込み済みの Windows ホスト（windows-host-*-linked.zip）・開発者モード同梱ZIPと、それぞれの `.zip.sha256` をまとめます。Windowsホスト単体とDevバンドル内のホストは対象IDが異なり、未署名の公開候補は -Unsigned を指定し、リリースノートに未署名と明記します。上表はローカル検証用の実物一覧であり、一般配布用セットとは別です。[作成・公開手順](../docs/release/GITHUB-RELEASE.md)

## 公開担当者の入口

- [ストア登録・公開手順](../docs/release/chrome-web-store/REGISTER.md)
- [転記用資料・画像・審査用テスト手順](../docs/release/chrome-web-store/SUBMISSION.md)
- [GitHub用 利用者README](../README.md) ／ [開発者README](../README.dev.md)
- [公開前セキュリティレビュー](../docs/security/PRE_RELEASE_REVIEW.md)

公式IDは [store.json](store.json) に登録済みです。ストアダッシュボードに添付するのは拡張ZIPだけです。審査・配布には公開URLと申告内容を確定してください。Windows連携の一般配布には、公式IDを組み込んだホストと実際のストア版との動作確認が必要です。未署名の場合はその旨を明記します。

# ライブSS撮影ツール v0.5.12：配布物一覧

このフォルダはローカルのリリース候補です。Chromeウェブストアへの提出、GitHubへのアップロード・公開は未実施です。

| ZIP | 使う場面 | 同梱物・制限 |
|---|---|---|
| [streaming-snap-tool-0.5.12-chrome-store.zip](streaming-snap-tool-0.5.12-chrome-store.zip) | Chromeウェブストアにアップロードする唯一のZIP。拡張単体でも使える。 | Chrome拡張のみ（17ファイル）。ZIP直下に `manifest.json`。WindowsのEXEなし。同じ拡張が、任意のWindows連携にも対応する。 |
| [streaming-snap-tool-0.5.12-windows-host-x64.zip](streaming-snap-tool-0.5.12-windows-host-x64.zip) | Windows連携だけをローカルで試す。 | ホスト・連携設定ツール・付属文書（6ファイル）。拡張なし。未署名、正式ストアID未組み込み。一般公開用Windowsホストの代替にしない。 |
| [streaming-snap-tool-0.5.12-developer-mode-bundle.zip](streaming-snap-tool-0.5.12-developer-mode-bundle.zip) | 利用者がZIPを一つ展開し、Chromeのデベロッパー モードで導入する。 | 上記2つの実体を `extension/` と `windows-host/` に分け、`README.md`・`README.ai.md`・`PRIVACY.md` を追加（計26ファイル）。ストア提出不可。Windowsは任意、未署名のローカル検証用。 |

ZIPごとのSHA-256は同名の `.zip.sha256` に記載。

- Chrome用：`9e17aa8b59789e6325451a8b76f59f16ff8fb779c817683366790af08d52c892`
- Windows用：`994e6fedc1838951a25c77351dc70d7c73c6c6c8a4ae7a1d08b17d9b8970465d`
- 同梱版：`2223fb5d9da287fe0c3cb856f5f9b8413d879b48b9d289dbf84e8f0d79463559`

同梱版の拡張17ファイルとホスト6ファイルは、それぞれ個別ZIPの中身とバイト単位で一致。展開した `extension/` を隔離Chrome 159に読み込んで設定画面を表示し、展開したWindows版の登録・画面の隔離25項目に合格。個別ZIPは再ビルドしていません。[v0.5.12実機受入と回帰](streaming-snap-tool-0.5.12-acceptance.md)。

## 公開担当者の入口

- [ストア登録・公開手順](../docs/release/chrome-web-store/REGISTER.md)
- [転記用資料・画像・審査用テスト手順](../docs/release/chrome-web-store/SUBMISSION.md)
- [GitHub用 利用者README](../README.md) ／ [開発者README](../README.dev.md)
- [公開前セキュリティレビュー](../docs/security/PRE_RELEASE_REVIEW.md)

次は、ストアダッシュボードに拡張だけを下書き登録し、公式IDを取得する段階です。審査・配布には公開URLと申告内容を確定してください。Windows連携の一般配布には、公式IDを組み込んだホスト、署名、実際のストア版との動作確認も必要です。

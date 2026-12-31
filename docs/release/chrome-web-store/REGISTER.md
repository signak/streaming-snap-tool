# Chrome ウェブストア：初回登録から一般公開まで

**対象：Streaming Snap Tool v0.5.14。** ローカル受入は完了。下書き登録に使うZIPと資料は準備済み。本手順は提出・公開を実行した記録ではない。公開用Windowsホストの公式ID・署名、公開URL、ストア版実機確認（REL-02）は未完了。

## 1. デベロッパーダッシュボードに下書きを作る

1. 公開を管理するGoogleアカウントで[デベロッパー登録](https://developer.chrome.com/docs/webstore/register/)を済ませ、[アカウント設定](https://developer.chrome.com/docs/webstore/set-up-account)と2段階認証を確認する。未登録なら規約と画面に表示される登録料を本人が確認する。販売者などの申告が表示されたら実態に沿って回答する。
2. [Developer Dashboard](https://chrome.google.com/webstore/devconsole) の「新しいアイテムを追加」で、`release/streaming-snap-tool-0.5.14-chrome-store.zip` **だけ**をアップロードする。WindowsホストZIPや同梱ZIPは提出しない。ZIP直下の `manifest.json` が対象。アップロード後に版と名前を照合し、下書きのまま保存する。
3. アイテムの「パッケージ」欄の拡張機能ID（英小文字32文字）を控える。開発者モードで読み込んだ拡張のIDとは別に管理する。正式候補は同じストアアイテムを更新し、別アイテムを作り直さない。

## 2. 審査に必要なURLとダッシュボードの項目を整える

| 欄／準備 | 入れる内容 | 確認 |
|---|---|---|
| ストアの掲載情報 | [提出シート](SUBMISSION.md) の説明文・日本語・カテゴリ・画像 | 実際の設定画面と説明を照合する。指定サイズのPNGアイコンとスクリーンショットを使う。 |
| プライバシー | 単一目的、各権限の説明、データの扱い・リモートコードに関する回答、公開したプライバシー方針のURL | 動画フレームや現在のページURL・タイトルのローカル処理も説明する。「外部送信なし」を「データを扱わない」と取り違えない。申告文は統一する。 |
| 審査用手順 | [提出シート](SUBMISSION.md) の手順と、ログイン不要のHTTPSデモURL | 自作・無音の [fixture.html](../../../test/fixture.html) を静的にホストすればよい。サーバー側の処理は不要。ブラウザでログアウトした状態から開き、動画再生・単体撮影を確認する。ローカルのIPアドレスは審査担当には使えない。 |
| 公開先・問い合わせ | GitHubのリポジトリ／Releasesと問い合わせ窓口、公開したプライバシー方針 | 公開範囲・名称・ライセンスは公開担当者が決める。リンク切れやログイン要求がないか、対象の読者として確かめる。未確定URLはダッシュボードに入力しない。 |
| 配布設定 | 無料。最初は信頼できるテスターだけに公開する案 | 「限定公開（Unlisted）」はURLを知る人がインストールできる。「非公開（Private）」と混同しない。非公開の対象・地域を確認し、信頼できるテスターのGoogleアカウントを指定する。 |

## 3. Windows公開候補を作り、限定配布で組み合わせを確認する

1. 保存済みの公式IDが [release/store.json](../../../release/store.json) と一致することを確認し、登録済みのChrome ZIPを指定して、[GitHub Releasesの配布スクリプト](../GITHUB-RELEASE.md)でWindows候補をビルドする。当面は配布用の未署名モードを使い、ローカル試行用のZIPは代用しない。
2. 審査・限定配布に進めるときは、提出内容と可視性を再確認してから「審査に提出」を押す。すぐに配布したくない場合は自動公開を選ばず、審査後に手動で公開する。審査合格までストアからのインストールはできない。
3. 公開担当者の承認後、非公開のテスター向けとしてインストール可能にする。対象アカウントのChromeで実際のストア版をインストールし、IDがホスト側の公式IDと一致することを確認する。自作のデモ動画で単体PNG保存、Windowsホストの登録・連携保存・解除、再読み込みなしのモード切替を確認する。開発者モード版での合格で代用しない。
4. 公開前セキュリティの残項目、署名、正式ストア版との実機確認、配布・サポート・プライバシー・デモURLがすべて揃ったら、正式公開を判断する。非公開から切り替える場合は、同じアイテムの可視性を変更し、必要な再提出・公開操作を行う。公式連携用Windows ZIPは[GitHub Releasesの3点セット](../GITHUB-RELEASE.md)の一つとして配布する。

公式資料：[初回公開と手動公開](https://developer.chrome.com/docs/webstore/publish)／[配布設定](https://developer.chrome.com/docs/webstore/cws-dashboard-distribution)／[更新・公開範囲の変更](https://developer.chrome.com/docs/webstore/update)／[プライバシー欄](https://developer.chrome.com/docs/webstore/cws-dashboard-privacy)／[画像要件](https://developer.chrome.com/docs/webstore/images)。

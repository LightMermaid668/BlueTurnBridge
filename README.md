# BlueTurn Bridge (iRig BlueTurn → iPhone → Windows)

Windows では HID ドライバーが拒否されて使えない **iRig BlueTurn** を、iPhone を中継して Windows で使えるようにするためのソフトです。

```
[iRig BlueTurn] --(Bluetooth LE HID)--> [iPhone: BlueTurn Bridge アプリ]
                                             |
                                             | Wi-Fi (同一ネットワーク / TCP 47832)
                                             v
                                   [Windows: BlueTurnBridge.exe]
                                             |
                                             v
                                    ページめくりアプリへキー入力
                                    (PageUp / PageDown / 矢印キー)
```

- **iPhone アプリ**: iRig BlueTurn から届いたキー（PageUp / PageDown / 上下左右）を受け取り、Wi-Fi 経由で PC へ送ります。
- **Windows アプリ**: iPhone からキーを受け取り、キーボード入力を PC に送ります（`BlueTurnBridge.exe` は同梱済み）。
- ペダルと iPhone の Bluetooth ペアリングは、iPhone の「設定 > Bluetooth」から通常どおり行います。
- iPhone アプリはフォアグラウンドで動かす必要があります（画面の自動ロックは抑止します）。

> **公開リポジトリ**: https://github.com/LightMermaid668/BlueTurnBridge
> **ビルド済み IPA**: [Releases](https://github.com/LightMermaid668/BlueTurnBridge/releases) から `BlueTurnBridge-unsigned.ipa` をダウンロードできます（このフォルダの `dist\BlueTurnBridge-unsigned.ipa` にもあります）。

---

## フォルダ構成

```
BlueTurnBridge/
├─ README.md
├─ dist/BlueTurnBridge-unsigned.ipa  ビルド済み無署名 IPA（GitHub Releases にも添付）
├─ windows/
│  ├─ BlueTurnBridge.cs          Windows 側ソース (C#)
│  ├─ build.ps1                  ビルド用スクリプト
│  └─ dist/BlueTurnBridge.exe    ビルド済み実行ファイル
├─ ios/
│  ├─ project.yml                XcodeGen プロジェクト定義
│  ├─ Support/Info.plist
│  └─ BlueTurnBridge/            Swift ソース
│     ├─ BlueTurnBridgeApp.swift
│     ├─ ContentView.swift
│     ├─ KeyCaptureView.swift
│     └─ BridgeServer.swift
└─ .github/workflows/build-ipa.yml   GitHub Actions で無署名 IPA を作るワークフロー
```

---

## 使い方

### 1. iPhone 側の準備

1. App Store ではなく、下の手順で作成した **IPA をサイドロード**して「BlueTurn Bridge」をインストールします。
2. iPhone の「設定 > Bluetooth」で **iRig BlueTurn** をペアリングします（まだの場合）。
3. 「BlueTurn Bridge」アプリを開きます。
   - 初回起動時に「ローカルネットワーク」の許可を求められたら **許可** します。
     （うっかり拒否した場合は「設定 > プライバシーとセキュリティ > ローカルネットワーク」で「BlueTurn Bridge」を ON にしてください）
   - 画面に **4 桁の PIN**、**最後のキー**、**iPhone の IP** が表示されます。
   - この画面を開いている間は自動ロックしません。アプリを閉じたりバックグラウンドに送るとキーは転送されません。

### 2. Windows 側の準備

1. `windows\dist\BlueTurnBridge.exe` を起動します（初回は SmartScreen の警告が出る場合があります。「詳細情報」→「実行」）。
2. 起動すると自動で iPhone を検索します。見つかると「iPhone の IP」欄に自動入力されます。
   - 見つからない場合は、iPhone アプリ画面の下に表示される「iPhone の IP」を手入力してください。
3. iPhone アプリに表示された **PIN** を入力して「**接続**」を押します。
4. 「接続済み」と表示されたら、**ページめくりしたいアプリ（例: enScore など）を前面にして**、ペダルを踏みます。

> 接続後は `BlueTurnBridge.exe` のウィンドウを最小化してもキーは送られます（入力先は「現在アクティブなウィンドウ」）。

### 3. キーの変換（必要に応じて）

- BlueTurn のモードが「矢印キー」になっていて、アプリ側が PageUp / PageDown を必要とする場合は、Windows アプリの
  **「矢印キーを PageUp / PageDown に変換して送る」** にチェックを入れてください。
  - ↑ または ← → **PageUp**
  - ↓ または → → **PageDown**
  - PageUp / PageDown はそのまま
- 変換オフのときは、ペダルが送ったキー（↑ ↓ ← → PageUp PageDown）をそのまま送ります。

### BlueTurn のモードについて

iRig BlueTurn は起動時に押しているペダルで送信キーが変わる 3 モードがあります（詳細は BlueTurn の取扱説明書を参照）。

| モード | 送られるキー | 変換チェック オフ | 変換チェック オン |
|---|---|---|---|
| モード 1 | PageUp / PageDown | PageUp / PageDown | PageUp / PageDown |
| モード 2 | ↑ / ↓ | ↑ / ↓ | PageUp / PageDown |
| モード 3 | ← / → | ← / → | PageUp / PageDown |

- 一般的なページめくりアプリ（iPad 用の楽譜アプリなど）は PageUp / PageDown でページを送るものが多いので、**モード 1** がおすすめです。
- モード 2 / 3 のときは、PC 側の「矢印キーを PageUp / PageDown に変換して送る」を ON にすると PageUp / PageDown として使えます。

---

## iPhone アプリ（IPA）の作り方

この PC は Windows のため、iPhone アプリのコンパイルには macOS 用の Xcode が必要です。**GitHub Actions（無料の macOS 実行環境）で無署名 IPA を自動ビルドするワークフロー**を同梱しているので、Mac がなくても IPA を作れます。

### 方法 A: GitHub Actions で作る（Mac 不要・おすすめ）

このプロジェクトはすでに公開リポジトリ（https://github.com/LightMermaid668/BlueTurnBridge ）にアップロード済みで、ビルドも成功しています。
**IPA だけ欲しい場合は [Releases](https://github.com/LightMermaid668/BlueTurnBridge/releases) から `BlueTurnBridge-unsigned.ipa` をダウンロード**してください。
ソースを変更した場合は、Actions タブの「Build unsigned IPA」を「Run workflow」で再実行すると新しい IPA が Artifacts にできます。

以下は、自分のリポジトリで一からビルドしたい場合の手順です。

1. GitHub にログインし、新しいリポジトリを作成します（Private で OK、README などは追加しない）。
2. `BlueTurnBridge` フォルダを開き、中の項目（`.github`・`ios`・`windows`・`README.md`・`.gitignore`）を **すべて選択** して、リポジトリ直下へアップロードします。
   - `.github/workflows/build-ipa.yml` がリポジトリ直下の `.github/workflows/` に来るようにしてください。
     `BlueTurnBridge` フォルダごとドラッグすると 1 階層深くなり、Actions が動かないので注意してください。
   - Web の「Add file → Upload files」で中の項目をまとめてドラッグ＆ドロップするか、GitHub Desktop を使うと確実です。
   - `.github` がアップロードできない場合は、GitHub の「Add file → Create new file」でファイル名に
     `.github/workflows/build-ipa.yml` と入力し、中身を貼り付けてください。
3. アップロード（push）すると **Actions** タブの「**Build unsigned IPA**」が自動実行されます（手動なら「Run workflow」）。
4. 実行が完了したら、その実行ページ下部の **Artifacts** から `BlueTurnBridge-unsigned-ipa.zip` をダウンロードし、展開します。
   - 中に `BlueTurnBridge-unsigned.ipa` が入っています。

### 方法 B: Mac がある場合

```bash
brew install xcodegen
cd BlueTurnBridge/ios
xcodegen generate
open BlueTurnBridge.xcodeproj
```

Xcode で対象 iPhone を選び、Signing & Capabilities で自分の Apple ID（Personal Team）を設定して Run します（無料 Apple ID 可、7 日間有効）。

---

## IPA のサイドロード（Windows + Sideloadly）

無料の Apple ID で署名できます。特別な entitlements は使っていません。

1. Windows に [Sideloadly](https://sideloadly.io/) をインストールします。
2. Apple 公式サイトから **iTunes for Windows**（または Apple Devices）を入れて、iPhone を USB 接続し、「このコンピュータを信頼」を押します。
3. Sideloadly に `BlueTurnBridge-unsigned.ipa` をドラッグし、Apple ID を入力して **Start** を押します（2 要素認証のコードを聞かれたら入力）。
4. インストール後、iOS 16 以降は iPhone で:
   - 「設定 > プライバシーとセキュリティ > デベロッパーモード」を ON にして再起動
   - 「設定 > 一般 > VPN とデバイス管理」でデベロッパー APP を信頼
5. ホーム画面に「BlueTurn Bridge」が追加されます。

注意点:

- 無料 Apple ID の署名は **7 日で期限切れ**になります。Sideloadly の Auto-refresh や、AltStore / SideStore を使うと更新できます。
- バンドル ID の重複でエラーになる場合は、Sideloadly の詳細設定でバンドル ID を変更するか、`ios/project.yml` の `PRODUCT_BUNDLE_IDENTIFIER` を変更して再ビルドしてください。
- 既存アプリを上書きしたい場合は、同じ Apple ID・同じバンドル ID のまま入れ直してください。

---

## うまく動かないとき

| 症状 | 確認すること |
|---|---|
| PC が iPhone を検索で見つけない | 同じ Wi-Fi にいるか／iPhone アプリを開いているか／iPhone の「ローカルネットワーク」許可／Windows ファイアウォールの確認。だめなら iPhone アプリ下部の IP を PC の「iPhone の IP」に直接入力 |
| 検索も手入力もできない | iPhone の「設定 > プライバシーとセキュリティ > ローカルネットワーク」で「BlueTurn Bridge」が ON か確認／ルーターのプライベートセパレート（端末間通信禁止）や VPN を確認。iPhone の個人用ホットスポットに PC を接続する方法でも使えます |
| 初回接続だけタイムアウトする | 起動直後のローカルネットワーク許可ダイアログが閉じたあと、もう一度「接続」を押してください |
| PIN が違うと言われる | iPhone アプリを開くたびに PIN は変わります。画面の 4 桁を入力 |
| キーが PC に届かない | iPhone アプリが前面か（ロック・別アプリにしていないか）／ペダルが iPhone に接続されているか（アプリの「最後のキー」が変わるか）／PC アプリのログに「キー:」が出るか |
| ログにはキーが出るがアプリが反応しない | ページめくりしたいアプリを前面にする／変換チェックを切り替える／対象アプリを管理者で動かしている場合は `BlueTurnBridge.exe` も管理者で起動する |
| 画面が暗くなる | アプリを前面にしている間は自動ロックを抑止しますが、手動でロックした場合は解除してアプリを開き直してください |

- iPhone アプリをバックグラウンドに送るとキー入力は取れなくなります（iOS の仕様）。
- PIN は PC からの接続時に確認します。同じ LAN にいる人は PIN を知っていればキーを送れるので、PIN は教えないでください。
- Wi-Fi を使わずに使いたい場合は、iPhone の個人用ホットスポットに PC を接続してください。

---

## Windows アプリの再ビルド（必要な場合）

Visual Studio は不要です。Windows 標準の .NET Framework 4.x 付属コンパイラを使います。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File windows\build.ps1
```

`windows\dist\BlueTurnBridge.exe` が更新されます。

### 通信仕様（メモ）

- 検出: PC → UDP 47831 ブロードキャスト `BLUETURN_DISCOVER_V1`、iPhone → `BLUETURN_IPHONE_V1 <tcpPort> <name>`
- 接続: PC → iPhone の TCP 47832 へ接続（iPhone 側は待ち受けのみ。PC 側に受信用ポートは開きません）
- メッセージ: 1 行 1 JSON
  - PC → iPhone: `{"type":"hello","pin":"1234","name":"PC名"}`
  - iPhone → PC: `{"type":"ok"}` / `{"type":"error","reason":"bad_pin"}`
  - iPhone → PC: `{"type":"key","usage":78,"down":true}`（usage は USB HID Keyboard/Keypad の Usage ID: PageUp=75, PageDown=78, Right=79, Left=80, Down=81, Up=82）

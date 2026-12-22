# DukeBox

[English](README.md) | **日本語**

DukeBox は、PC 上のメディアファイル（動画・音楽・写真）を HTTP / HTTPS で宅内 LAN に配信する Jukebox サーバーアプリです。
フォルダーを登録しておくだけで中のファイルを自動的に検出し、スマートフォンやタブレットなどのクライアントアプリから一覧・再生できるようにします。

> [!WARNING]
> DukeBox には認証機能がありません。信頼できる宅内 LAN でのみ使用し、ポートをインターネットに公開しないでください。

## 主な機能

- **フォルダー監視による自動登録** — 登録したフォルダーを定期的（既定 1 分間隔）にスキャンし、ファイルの追加・更新・削除を反映します。サブフォルダーの再帰スキャンにも対応します。
- **チャンネル** — フォルダーを「チャンネル」に分類し、クライアント側でチャンネル単位に絞り込めます。
- **HTTP / HTTPS 配信** — 動画・音声は Range リクエストに対応しており、シーク再生が可能です。HTTP と HTTPS は同時に有効化できます。
- **自己署名証明書の生成** — HTTPS 用の PFX ファイルをアプリ内で作成できます。
- **mDNS によるサーバー広告** — `_booapi._tcp` サービスとして LAN に広告するので、対応クライアントは IP アドレスを入力せずにサーバーを見つけられます。
- **QR コードによるペアリング** — ホスト・ポート・証明書フィンガープリントを含む QR コードを表示し、[クライアント](#クライアント)（BooDroid など）に読み取らせてサーバーを登録できます。
- **配信用の最適化** — 登録時に MP4 / MP3 を Fast Start 化（メタデータを先頭に移動）し、写真は配信に適したサイズの JPEG に変換します。元ファイルは変更せず、変換結果はアプリのデータフォルダーに保存します。
- **動画の再エンコード** — 解像度・フレームレート・ビットレート・コーデック（H.264 / H.265）を指定して動画を変換できます。Windows 内蔵のエンコーダーのほか、FFmpeg も利用できます。
- **メディアの管理** — 名前・レーティング（5 段階）・マーク（Star / Flag / Heart）の編集と、チャンネル・種類・レーティング・マーク・日付範囲・テキストによる絞り込みができます。レーティングなどはクライアントからも変更できます。

### 対応ファイル形式

| 種類 | 拡張子 |
|---|---|
| 動画 | `.mp4` |
| 音声 | `.mp3` |
| 写真 | `.jpg` `.jpeg` `.png` |

## 動作環境

- Windows 10 version 1809 (build 17763) 以降 / Windows 11
- x64 / x86 / ARM64

.NET ランタイムと Windows App SDK はアプリに同梱されるため、別途インストールする必要はありません。

## インストール

[Releases](https://github.com/toyota-m2k/boo-dukebox/releases) から、次のいずれかをダウンロードしてインストールします。

| 形式 | ファイル | 備考 |
|---|---|---|
| MSI | `DukeBox-<version>-<arch>.msi` | 通常のインストーラー |
| MSIX | `DukeBox_<version>_<arch>.zip` | サイドローディング用。展開して同梱の `Install.ps1` を実行（証明書とパッケージをインストール） |

初回のサーバー起動時に Windows ファイアウォールの確認が表示された場合は、プライベートネットワークでの通信を許可してください。

## 使い方

### 1. メディアソースを登録する

起動すると設定画面が開きます。

1. **Channel** の `+` でチャンネルを追加します。
2. チャンネルを選択し、**Folder** の `+` またはエクスプローラーからフォルダー一覧へのドラッグ＆ドロップで、配信したいフォルダーを追加します。フォルダーごとにサブフォルダーを再帰的にスキャンするか選択します。

また、チャンネル一覧にフォルダーをドラッグ＆ドロップすると、フォルダー名のチャンネルを作成してフォルダーを追加できます。同名のチャンネルが既にある場合は追加できません。

### 2. サーバーを設定する

| 項目 | 説明 | 既定値 |
|---|---|---|
| HTTP / Port | HTTP での配信とポート番号 | 3030 |
| HTTPS / Port | HTTPS での配信とポート番号 | 3031 |
| mDNS Advertise | mDNS でサーバーを LAN に広告する | - |
| Server Name | クライアントに表示されるサーバー名 | DukeBox |
| Auto Start | アプリ起動時に自動でサーバーを開始する | オフ |

HTTPS を有効にした場合は、**PFX File Path** と **PFX Password** に証明書を指定します。
証明書がなければ **Generate...** から自己署名証明書を作成できます（CN、DNS 名、IP アドレス、有効期間を指定）。

### 3. サーバーを開始する

**Start Server** を押すとサーバーが起動し、メディア一覧画面に切り替わります。

- 右上の QR ボタンでペアリング用 QR コードを表示します。
- 一覧のセルをダブルクリックするか、右クリックメニューの **Properties** を選ぶと、プロパティダイアログで名前・レーティング・マークなどを編集できます。
- 右クリックメニューからは、動画の変換（Convert）、関連付けられたアプリでの再生（Play）、エクスプローラーで表示（Open in Explorer）も行えます。
- 画面右側にサーバーのログが表示されます。
- **Stop Server** で設定画面に戻ります。

### FFmpeg を使う（任意）

動画の変換に FFmpeg を使う場合は、設定画面の **Setup FFMpeg Path** で `ffmpeg.exe` の場所を指定します（PATH の通った FFmpeg も利用できます）。
FFmpeg は DukeBox には同梱されていません。

## クライアント

DukeBox は BooTube 互換の REST API を提供します。次のプレーヤーアプリから利用できます。

| アプリ | プラットフォーム | 説明 |
|---|---|---|
| [ButlerDeck](https://github.com/toyota-m2k/boo-win) | Windows | Windows 版プレーヤーアプリ。DukeBox のソース動画の簡単な編集機能つき |
| [BooDroid](https://github.com/toyota-m2k/boodroid) | Android | Android 版プレーヤーアプリ |
| [BooTauri2](https://github.com/toyota-m2k/boo-tauri2) | Windows / Mac / iOS / Android | クロスプラットフォーム版プレーヤー（Experimental） |

同じプロトコルに基づくサーバーアプリに [BooTube](https://github.com/toyota-m2k/ytplayer/blob/main/README.ja.md) があります。こちらは YouTube から取得した動画を宅内 LAN で共有するサーバーです（実験目的の実装のため、インストーラーはありません）。

ブラウザーなどから `http://<PCのIPアドレス>:3030/nop` にアクセスすると、サーバーの疎通を確認できます。

### API の概要

| メソッド | パス | 説明 |
|---|---|---|
| GET | `/nop` | 疎通確認 |
| GET | `/capability` | サーバーの機能情報 |
| GET | `/categories` | チャンネル一覧 |
| GET | `/marks` | マーク一覧 |
| GET | `/ratings` | レーティング一覧 |
| GET | `/list` | メディア一覧 |
| GET | `/check?date=<ms>` | 指定日時以降に登録されたメディアの確認 |
| GET | `/video?id=<id>` `/audio?id=<id>` `/photo?id=<id>` `/item?id=<id>` | メディア本体の取得（動画・音声は Range 対応） |
| GET / PUT | `/chapter` | チャプターの取得・更新 |
| GET / PUT | `/reputation` | レーティング・マークの取得・更新 |
| PUT | `/props` | 名前・ラベル・レーティング・マークの更新 |
| GET / PUT | `/current` | サーバー画面で選択中のアイテムの取得・設定 |

`/list` は次のクエリパラメーターで絞り込めます。

| パラメーター | 説明 |
|---|---|
| `c` | チャンネル名 |
| `r` | レーティングの下限 |
| `m` | マーク（`.` 区切りで複数指定） |
| `f` | 種類（`v`: 動画 / `a`: 音声 / `p`: 写真 の組み合わせ） |
| `t` | 名前・ラベルの検索文字列 |

レスポンスは JSON です。

## データの保存場所

データベース（`DukeBox.db`）と配信用に変換したファイル（`Conv` フォルダー）は、次の場所に保存されます。

| インストール形式 | 場所 |
|---|---|
| MSI | `%LOCALAPPDATA%\DukeBox` |
| MSIX | パッケージのローカルデータフォルダー |

PFX のパスワードを含む設定値は、このデータベースに平文で保存されます。

## ビルド

### 必要なもの

- Visual Studio 2026（「WinUI アプリケーション開発」ワークロード）
- .NET 10 SDK

### 手順

共通ライブラリ [win-boo-lib](https://github.com/toyota-m2k/win-boo-lib) を Git サブモジュールとして参照しているため、サブモジュールごとクローンします。

```powershell
git clone --recurse-submodules https://github.com/toyota-m2k/boo-dukebox.git
```

既にクローン済みでサブモジュールが空の場合は、次を実行します。

```powershell
git submodule update --init
```

`DukeBox.slnx` を Visual Studio で開き、`DukeBox` をスタートアッププロジェクトにしてビルド・実行します。

### インストーラーの作成

`installer` フォルダーのスクリプトで配布パッケージを作成します。出力先は `installer\out` です。

| スクリプト | 内容 |
|---|---|
| `make-all.ps1` | バージョン更新 → MSIX 作成 → MSI 作成をまとめて実行 |
| `update-version.ps1` | `Package.appxmanifest` のバージョンを上げ、`DukeBox.csproj` に反映 |
| `make-package.ps1` | サイドローディング用 MSIX パッケージ（ZIP）を作成 |
| `make-msi.ps1` | MSI インストーラーを作成（WiX Toolset v5 を使用。未導入なら自動でインストール） |

```powershell
.\installer\make-all.ps1                # x64
.\installer\make-all.ps1 -Arch arm64    # ARM64
.\installer\make-all.ps1 -SyncOnly      # バージョンを上げずに作成
```

MSIX パッケージの署名には、`DukeBox.csproj` の `PackageCertificateThumbprint` で指定した証明書が必要です。自分の環境でビルドする場合は、手元の証明書の拇印に書き換えてください。

## プロジェクト構成

```plaintext
DukeBox/                アプリ本体 (WinUI 3)
├─ DB/                  データベース (SQLite / Entity Framework Core)
├─ DI/                  サービス (HTTP サーバー、DB、設定、スキャンなど)
├─ model/               モデルのインターフェイス
├─ scanner/             フォルダースキャンとメタデータ取得
└─ view/                画面、ダイアログ、ViewModel
UnitTests/              単体テスト
external/win-boo-lib/   共通ライブラリ (サブモジュール)
installer/              MSI / MSIX 作成スクリプト
```

### 使用している主なライブラリ

- [Windows App SDK](https://github.com/microsoft/WindowsAppSDK) (WinUI 3)
- [Entity Framework Core](https://github.com/dotnet/efcore) (SQLite)
- [ReactiveProperty](https://github.com/runceel/ReactiveProperty)
- [WinUI.TableView](https://github.com/w-ahmad/WinUI.TableView)
- [QRCoder](https://github.com/Shane32/QRCoder)

## ライセンス

DukeBox は [GNU General Public License v3.0](LICENSE) のもとで公開しています。

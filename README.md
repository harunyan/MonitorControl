# MonitorControl (MoniCon)

Windows 10 / 11 および macOS（Apple Silicon）環境において、**DDC/CI（Display Data Channel Command Interface）** 等を利用して複数の外部モニターおよび内蔵ディスプレイの輝度・コントラスト・入力ソース・HDR 等を一元制御するためのデスクトップアプリケーションです。

> [!NOTE]
> 本プロジェクトは現在開発中です（現在のベースバージョン: `0.7.2` / Windows 版実行ファイル名: `MoniCon.exe`）。詳細な仕様と今後の開発計画は [機能仕様書](docs/FEATURES.md) および [実装ロードマップ](docs/ROADMAP.md) をご覧ください。

---

## 主な機能（実装済み）

- **モニター配置の可視化（配置図キャンバス）**
  - OS 上の実際のディスプレイ配置（左右・上下・解像度差・縦向きディスプレイの縮小表示・プライマリ表示）を比例スケーリングして表示します。
  - 配置図上のモニターをクリックして対象を切り替えられます（境界スプリッターによるエリア比率調整にも対応）。
- **DDC/CI ＆ WMI によるハードウェア制御**
  - **外部モニター（DDC/CI）**: 輝度（`VCP 0x10`）・コントラスト（`VCP 0x12`）のスライダー調整（デバウンス送信・リトライ制御・輝度スケール補正・スリープ/休止復帰時の輝度復元付き）。
  - **ノート PC 内蔵ディスプレイ（WMI）**: `WmiMonitorBrightness` を用いた内蔵画面の輝度調整にも対応。
- **モニター単位の HDR ON / OFF 切り替え（Windows）**
  - Windows 11 24H2 以降の ACM（広色域）分離環境を含む DisplayConfig API に対応し、HDR 対応モニターごとに独立して HDR を切り替えられます。
- **全画面一括 画面 OFF（省電力モード）**
  - ボタンまたはショートカットから全ディスプレイを省電力 OFF にでき、マウスやキーボード操作で自動復帰します。
- **入力ソース（`VCP 0x60`）の表示・名称変更・切り替え**
  - Capabilities から対応入力コードを自動検出し、現在使用中の入力を表示します。
  - 各入力コードに対して任意の表示名（例：`HDMI 3`、`USB-C`）を設定でき、左端のグリップ（`⋮⋮`）を掴んでリアルタイムにドラッグ並び替えが可能です。
- **設定の自動保存・復元**
  - 輝度スケール補正、カスタム入力名、入力ソースの並び順、モニターの並び順、ウィンドウサイズ・位置、取得済み入力コードキャッシュを `%LocalAppData%\MonitorControl\settings.json` へ自動保存します。
- **タスクトレイ常駐・クイック操作・右クリックメニュー起動・自動起動**
  - トレイ左クリックから全モニターの輝度・入力ソースを素早く操作でき、閉じるボタンでトレイへ格納されます。
  - 二重起動防止（既存ウィンドウ前面表示）および Windows サインイン時の自動起動（`--minimized` トレイ最小化起動）に対応しています。
  - Windows ではデスクトップ／フォルダ背景の右クリックメニュー（`Shift + 右クリック` 等）から「MoniCon を開く」でカーソル近辺に設定画面を開くオプションも備えています。
- **グローバルショートカット ＆ OSD**
  - 他アプリ操作中でもキーショートカットで輝度・コントラスト（増減および指定値への直接設定）・入力切替・入力巡回・HDR 切替・全画面 OFF を実行でき、対象モニターへ半透明 OSD を表示します。
- **GitHub Releases 自動更新通知・自己更新**
  - 設定画面を開いた際に新バージョンを確認し、通知バーの「今すぐ更新」からダウンロード・差し替え・再起動を行えます。
  - Windows 環境では `.NET 10 Desktop Runtime` の導入有無を自動判別し、導入済み環境では軽量版（`-fd.zip`）、未導入環境ではランタイム同梱版（`win-x64.zip`）を選択して更新します。
- **多言語対応 ＆ テーマ切り替え**
  - システム言語追従（既定）および英語 / 日本語のリアルタイム切り替えに対応しています。
  - Windows 11 準拠の Mica 背景およびシステム / ライト / ダークのテーマ切り替えに対応しています。
- **macOS（Apple Silicon）対応（`MonitorControl.Mac`）**
  - `CoreGraphics` / `CoreDisplay` による接続ディスプレイ検出・配置取得・構成変更の自動追従に対応しています。
  - Apple Silicon 環境の `IOAVService`（I2C）を用いた外部モニターの DDC/CI（輝度・コントラスト・入力ソース・Capabilities）制御に対応しています。
  - `DisplayServices` フレームワークを用いた内蔵ディスプレイ等の輝度制御に対応しています。
  - Avalonia ベースの半透明 OSD 表示、Carbon `RegisterEventHotKey` によるグローバルホットキー、`LaunchAgents`（`--minimized`）によるログイン時自動起動、メニューバー常駐に対応しています。

---

## 今後の予定（ロードマップ抜粋）

- WinGet (`winget-pkgs`) でのパッケージ配布対応（申請中）
- Microsoft Store（MSIX パッケージング）での配布対応
- Mac App Store での配布検討

詳細は [docs/ROADMAP.md](docs/ROADMAP.md) を参照してください。

---

## 技術スタック

| 項目 | 技術 / ライブラリ |
| :--- | :--- |
| **共通コア** | .NET 10 (`MonitorControl.Core`) / `CommunityToolkit.Mvvm` |
| **Windows UI / API** | WPF (`net10.0-windows`) / `WPF-UI` / `Microsoft.Windows.CsWin32` (`dxva2.dll`, `user32.dll`, `gdi32.dll`) |
| **macOS UI / API** | Avalonia (`net10.0`) / `CoreGraphics` / `IOKit` (`IOAVService`) / `DisplayServices` / `Carbon` |
| **DI** | `Microsoft.Extensions.DependencyInjection` |
| **バージョン管理** | `Directory.Build.props` による単一ソース管理 |

---

## 動作要件

- **Windows**: Windows 10 または Windows 11
- **macOS**: macOS（Apple Silicon 環境推奨）
- 制御対象の外部モニター側で **DDC/CI が有効** になっていること
- ビルド・ソースからの実行には **.NET 10 SDK** が必要です（[global.json](global.json) で SDK バージョンを指定）

---

## ビルドと実行方法

### Windows

```powershell
# 依存パッケージの復元とビルド
dotnet build MonitorControl.slnx

# 単体テストの実行
dotnet test tests/MonitorControl.Tests/MonitorControl.Tests.csproj

# アプリケーションの起動
dotnet run --project src/MonitorControl/MonitorControl.csproj
```

### macOS

```zsh
# 依存パッケージの復元とビルド
dotnet build src/MonitorControl.Mac/MonitorControl.Mac.csproj

# アプリケーションの起動
dotnet run --project src/MonitorControl.Mac/MonitorControl.Mac.csproj
```

---

## ディレクトリ構成

```text
MonitorControl/
├── Directory.Build.props       # バージョン番号・静的解析設定の一元管理
├── global.json                 # .NET 10 SDK バージョン固定
├── LICENSE                     # MIT ライセンス
├── MonitorControl.slnx         # ソリューションファイル
├── docs/
│   ├── FEATURES.md             # 機能仕様書
│   └── ROADMAP.md              # 時系列実装ロードマップ
├── packaging/
│   └── winget/                 # WinGet 配布用マニフェスト
├── scripts/                    # リリース・マニフェスト更新スクリプト
├── src/
│   ├── MonitorControl.Core/    # 共通モデル・ViewModel・サービスインターフェース
│   ├── MonitorControl/         # Windows (WPF) アプリケーション本体
│   └── MonitorControl.Mac/     # macOS (Avalonia) アプリケーション本体
└── tests/
    └── MonitorControl.Tests/   # xUnit 単体テストプロジェクト
```

## バージョン管理

アプリのバージョン番号は [Directory.Build.props](Directory.Build.props) 内の `<VersionPrefix>` にて一元管理しています。

## ライセンス

本プロジェクトは [MIT License](LICENSE) のもとで公開されています。

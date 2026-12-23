# MonitorControl 実装ロードマップ（時系列計画）

本ドキュメントは、MonitorControl の開発を段階的かつ確実に進めるための時系列実装計画です。各フェーズは前のフェーズの成果物を土台として進行します。

---

## 全体タイムライン

```mermaid
flowchart LR
    P0["Phase 0<br/>プロジェクト基盤 (完了)"] --> P1["Phase 1<br/>DDC/CI コア (完了)"]
    P1 --> P2["Phase 2<br/>配置図 UI・設定画面 (完了)"]
    P2 --> P3["Phase 3<br/>トレイ常駐・ポップアップ (完了)"]
    P3 --> P4["Phase 4<br/>ホットキー・OSD (完了)"]
    P4 --> P5["Phase 5<br/>入力切替・永続化 (完了)"]
    P5 --> P6["Phase 6<br/>機能拡張・macOS 対応 (完了)"]
    P6 --> P7["Phase 7<br/>GitHub / WinGet / Store 配布 (進行中)"]
```

---

## フェーズ別詳細計画

### Phase 0: プロジェクト基盤構築（完了）
| 項目 | 内容 |
| :--- | :--- |
| **目的** | .NET 10 (LTS) + WPF による開発基盤と単一バージョン管理の確立 |
| **主なタスク** | ・`global.json` による .NET 10 SDK 固定<br>・`Directory.Build.props` によるバージョン・静的解析の一元管理<br>・WPF + WPF-UI + CsWin32 + MVVM + Tray ライブラリの導入<br>・仕様書（[FEATURES.md](FEATURES.md)）とロードマップの作成 |
| **完了条件** | ソリューションがエラーなくビルドでき、モダン UI の空ウィンドウが起動すること |

---

### Phase 1: ディスプレイ検出と DDC/CI コア実装（完了）
| 項目 | 内容 |
| :--- | :--- |
| **目的** | Windows 上のモニター構成取得と DDC/CI 通信の確立 |
| **主なタスク** | ・`NativeMethods.txt` に `EnumDisplayMonitors`, `GetMonitorInfo`, `QueryDisplayConfig`, `GetPhysicalMonitorsFromHMONITOR`, `GetVCPFeatureAndVCPFeatureReply`, `SetVCPFeature`, `DestroyPhysicalMonitors` 等を定義<br>・`MonitorService`（ディスプレイ列挙・座標・モデル名取得・`WM_DISPLAYCHANGE` 監視）の実装<br>・`DdcCiService`（非同期キュー・デバウンス・リトライ付きの VCP 読み書き）および WMI 内蔵ディスプレイ制御の実装<br>・物理モニターハンドルの安全な解放処理（`IDisposable`） |
| **完了条件** | 接続中の全モニターの座標・名称・現在輝度が取得でき、コードから輝度を変更できること |

---

### Phase 2: モニター配置可視化 UI と基本操作（完了）
| 項目 | 内容 |
| :--- | :--- |
| **目的** | 「画面の置き方や並びが分かる UI」の実装と基本操作の提供 |
| **主なタスク** | ・仮想デスクトップ座標 `(Left, Top, Width, Height)` をコンテナサイズへ比例スケーリングするレイアウト計算ロジックの実装（縦向きディスプレイの縮小表示対応含む）<br>・配置図キャンバスコントロール（モニター枠、識別番号、モデル名、輝度表示、入力ソース表示、選択ハイライト）の作成<br>・選択中モニターの輝度・コントラスト調整 UI（スライダー＋数値表示・輝度スケール補正）の実装 |
| **完了条件** | OS のディスプレイ設定と同じ並びでモニターが画面上に表示され、クリック選択して輝度をリアルタイム調整できること |

---

### Phase 3: タスクトレイ常駐とクイックポップアップ（完了）
| 項目 | 内容 |
| :--- | :--- |
| **目的** | バックグラウンド常駐と日常的な素早い操作体験の実現 |
| **主なタスク** | ・`H.NotifyIcon.Wpf` を使ったタスクトレイ常駐・ウィンドウ閉じる時のトレイ最小化対応<br>・トレイ左クリックで開くクイック操作フライアウト（接続モニター一覧＋輝度・入力ソース操作）の作成<br>・トレイ右クリックメニュー（設定を開く／モニター再検出／終了）および二重起動防止・デスクトップ右クリックメニュー（`--at-cursor`）の実装 |
| **完了条件** | メインウィンドウを閉じてもトレイに常駐し、トレイから全モニターの輝度をすぐ操作できること |

---

### Phase 4: グローバルショートカットと OSD 表示（完了）
| 項目 | 内容 |
| :--- | :--- |
| **目的** | キーボードショートカットからの制御と視覚フィードバックの実装 |
| **主なタスク** | ・`RegisterHotKey` を用いた `HotkeyService` の実装（登録・解除・衝突ハンドリング）<br>・ショートカット設定 UI（キー入力キャプチャ、対象モニター選択、輝度/コントラスト増減・固定値設定・入力切替・入力巡回・HDR 切替・全画面省電力 OFF）の作成<br>・操作時に対象モニターへ表示する半透明 OSD ウィンドウの実装（フェードアウト付き） |
| **完了条件** | 他アプリ使用中でも登録したキーショートカットでモニター制御が行え、OSD が表示されること |

---

### Phase 5: 入力ソース切替・設定永続化・自動起動（完了）
| 項目 | 内容 |
| :--- | :--- |
| **目的** | 実用ユーティリティとしての完成度向上 |
| **主なタスク** | ・DDC/CI Capabilities 文字列の解析による入力ソース（HDMI/DP/USB-C 等）一覧の自動抽出、独自コード上書き（REGZA RM-G277R 等）、カスタム名・ドラッグ並び替え対応<br>・設定（ショートカット、モニター別プリセット、輝度復元、UI 設定、多言語・テーマ）の JSON 永続化<br>・Windows サインイン時自動起動（`--minimized`）の実装 |
| **完了条件** | アプリ再起動後も設定とショートカットが復元され、入力切替を含めて日常運用できること |

---

### Phase 6: 機能拡張・macOS 対応（完了）
| 項目 | 内容 |
| :--- | :--- |
| **目的** | Core 共通化と macOS（Apple Silicon）対応および実運用機能の拡充 |
| **主なタスク** | ・`MonitorControl.Core` へのロジック分離と Avalonia による `MonitorControl.Mac` 実装（`IOAVService` / `DisplayServices` / `Carbon` ホットキー / `LaunchAgents` 自動起動）<br>・Windows 11 24H2 以降の ACM/HDR 分離に対応したモニター個別 HDR ON/OFF 切り替え（`DisplayConfig`）<br>・全画面一括の省電力画面 OFF 機能（`SC_MONITORPOWER` / macOS `pmset displaysleepnow`）<br>・Windows 実行ファイル名の `MoniCon.exe` 化およびタイトルバー（`MoniCon`）改善 |
| **完了条件** | Windows / macOS 両環境で主要機能が動作し、単体テストでコアロジックが検証されていること |

---

### Phase 7: パッケージングと配布（進行中）
| 項目 | 内容 |
| :--- | :--- |
| **目的** | GitHub Releases・WinGet・Microsoft Store / Mac App Store での公開 |
| **主なタスク** | ・✅ GitHub Actions（`release.yml`）による Windows（同梱版 / 軽量版 `-fd.zip`）および macOS（公証付き `.dmg` / `.zip`）自動ビルド・リリース<br>・✅ アプリ内自動更新（`.NET 10` ランタイム導入有無に応じた同梱版／軽量版の自動選択）<br>・🔄 WinGet (`winget-pkgs`) マニフェスト申請対応（`packaging/winget/`）<br>・⏳ MSIX パッケージング（Microsoft Store 配布対応）および Mac App Store 配布検討 |
| **完了条件** | 各配布チャネルから安定してインストール・更新できること |

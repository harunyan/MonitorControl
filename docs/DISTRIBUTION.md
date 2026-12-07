# MonitorControl 配布ガイド（WinGet / Microsoft Store）

## 1. GitHub Releases（自動ビルド）

[.github/workflows/release.yml](file:///D:/source/git/MonitorControl/.github/workflows/release.yml) により、`0.5.0` などのバージョンタグをプッシュすると、自動的に `win-x64` 自己完結型ビルドと ZIP 生成・GitHub Releases 公開が行われます。

---

## 2. WinGet 配布手順（`Veris.MoniCon`）

WinGet マニフェストのひな形は [packaging/winget/](file:///D:/source/git/MonitorControl/packaging/winget/Veris.MoniCon.yaml) に用意しています。

1. **マニフェストのハッシュ・バージョン更新**
   GitHub Release 公開後、PowerShell で以下を実行すると `Directory.Build.props` のバージョンに合わせて `InstallerUrl` と `InstallerSha256` が自動更新されます。
   ```powershell
   .\scripts\New-WingetManifest.ps1
   ```
2. **マニフェストの構文検証**
   ```powershell
   winget validate --manifest .\packaging\winget
   ```
3. **`winget-pkgs` への提出**
   - [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) をフォークし、`manifests/v/Veris/MoniCon/<バージョン>/` へ `packaging/winget/*.yaml` をコピーしてプルリクエストを作成します（または `wingetcreate submit` を利用）。

---

## 3. Microsoft Store（MSIX）配布時の準備ポイント

Microsoft Store へ提出する場合は、ソリューションへ **Windows Application Packaging Project**（または単一プロジェクト MSIX 構成）を追加し、以下に対応します。

- **バージョン同期**: [Directory.Build.props](file:///D:/source/git/MonitorControl/Directory.Build.props) の `VersionPrefix` を参照し、`Package.appxmanifest` のバージョンと一致させます。
- **自動起動 (`StartupTask`)**: `Package.appxmanifest` に `windows.startupTask` を宣言し、`IStartupService` でパッケージ環境時は `StartupTask` API を使うよう分岐します。
- **自己更新の抑止**: Microsoft Store 版ではストアが更新を管理するため、パッケージ環境時は `GitHubUpdateService` の自己更新を無効化します。

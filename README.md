# DroidManager

**A native, accessible Android app and device manager for Windows.**

DroidManager connects to Android phones over ADB. Its priorities are app inventory, complete APK backup (including split APKs), reliable reinstall/restore, and cautious package management.

> **Status: early development.** The current application supports read-only device discovery, installed-app inventory and a read-only Permissions Explorer, plus a manual GitHub Releases update check and About screen. APK backup, restore and permission changes are not implemented. No stable GitHub Release has been published yet.

## Principles

- **No WebView2, Electron or browser shell.** The Windows interface uses native WPF controls.
- **NVDA-first.** Keyboard operation, meaningful names, predictable focus, accessible tables, progress announcements and real Windows UI Automation tests are release requirements.
- **Backup before change.** APK export and restore come before debloating.
- **Local-first.** Device inspection, APK files, manifests and history stay on the PC. No account, telemetry or cloud service is required. The update check contacts GitHub only when the user selects the button.
- **Community data is advice, not authority.** Recommendation providers remain separate, with provenance and disagreements visible.
- **Free CI.** Public GitHub Actions uses standard Windows runners to test and publish x64 and ARM64 builds.

## Technology decision

DroidManager uses **C# / .NET 10 / WPF**. WPF provides native Windows controls and Windows UI Automation integration; it does not require WebView2.

The supplied reference projects informed the approach:

- [Taskmon](https://github.com/trypsynth/taskmon) is Zig/Win32. Its source shows how to add accessible descriptions to native controls using `IAccPropServices`. Its repository does not currently contain an automated test suite, so there are no Taskmon tests to transplant.
- [Paperback](https://github.com/trypsynth/paperback) is Rust/wxWidgets and contains real Windows UI Automation tests that launch the application and inspect controls and announcements. Its Windows build requires the WebView2 SDK, so we borrow its accessibility-testing approach, not its desktop stack.

Both reference repositories publish MIT licences. DroidManager's current UIA test is an original C# implementation of the same testing principle, not a copied test file. See [the technical decision](docs/TECHNICAL-DECISION.md).

## Features

| Area | Capability | Status |
|---|---|---|
| Device connection | Detect ADB, list devices and explain connection state | Implemented: read-only |
| Updates | Manually check the latest stable GitHub Release and open the matching x64/ARM64 package | Implemented; first release not yet published |
| About | Show app version, developer, copyright year, architecture and project licence status | Implemented |
| Installed apps | Read-only package inventory for one selected authorised device, split into User apps and System apps with shared local search, version code and selected-app version details | Implemented |
| Permissions | Read requested permissions, install-time grant records and per-user runtime grant states and flags for the selected app | Implemented: read-only |
| APK backup | Export base APK and every installed split into a readable app folder | Planned |
| Backup manifest | Record package/version/device details and SHA-256 hashes | Planned |
| Restore | Verify backups and reinstall one APK or a complete split set | Planned |
| Backup library | Browse and search local backups without a connected phone | Planned |
| Debloat | Disable, uninstall for user, and restore where Android permits | Planned |
| Recommendations | Independent community database adapters | Planned |
| History | Local audit trail of scans, exports, installs and changes | Planned |

## Installed apps

Open **Devices** and select one authorised device row. Open **Installed apps** and choose **Load installed apps for selected device**. DroidManager runs read-only Package Manager queries, pins both commands to the selected serial with ADB's `-s` option, and displays package type, package name, APK path and Android UID.

The inventory is split into **User apps** and **System apps** tabs. The **Search installed Android apps** field filters both tabs by package name, APK path or Android UID. Searching is local against the loaded inventory; it does not send more commands to the phone. Version codes appear in each list. Select an app and choose **Read details for selected app** to fetch its version name and any plain-text app label Android exposes. Many labels are stored as APK resources; those are not resolved yet, so DroidManager transparently shows the package identifier instead of inventing a friendly name. All metadata queries are read-only and pinned to the inventory's selected device.

## Permissions Explorer

Load an app inventory for one authorised device, select an app in **Installed apps**, then open **Permissions Explorer** and choose **Read permissions for selected app**. DroidManager uses `adb -s <serial> shell dumpsys package <package>`, so the query is pinned to the device that supplied the inventory.

The report keeps three sources separate: permissions requested by the app, install-time grant records, and runtime grant records. Runtime entries include the Android user ID and any flags reported by Package Manager. A requested permission is not automatically treated as granted. A requested permission with no matching grant record is shown as **No grant entry reported**, not as denied. The report's grant category is not a protection-level classification; normal, dangerous, signature, privileged and restricted permission policy still needs a separate analysis before permission changes can be offered.

The screen is read-only. It does not grant, revoke or otherwise change permissions. A later change feature will be limited to permissions Android actually allows to be changed, with one-at-a-time confirmation and a fresh read-back after every action. Special app access will be handled separately through the relevant Android Settings screen, not treated as a normal runtime-permission toggle.

## Updates and releases

Select **Check for updates** to query the GitHub Releases API. The app compares the release tag with its installed version and selects the exact package for the running Windows architecture:

- `DroidManager-win-x64.zip`
- `DroidManager-win-arm64.zip`

The download opens in the default browser. DroidManager does not silently download, replace or install itself. The updater uses only stable published releases; drafts and prereleases are not offered. A missing release is reported clearly.

Pushing a version tag such as `v0.1.0` starts the release workflow. It runs unit tests and Windows UI Automation tests, creates self-contained x64 and ARM64 ZIP packages, and attaches both to a GitHub Release. No release is created by ordinary commits to `main`.

The About screen shows the app version, developer, copyright year, current Windows architecture, repository link and licence status.

## Accessibility tests

The dedicated `DroidManager.Accessibility.Tests` project starts the real WPF application and checks its Windows UI Automation tree. It verifies accessible names, keyboard focusability, tab names, device and package table headers, the User apps and System apps tabs, the shared search field, the selected-app details control, the read-only Permissions Explorer tab, its keyboard-reachable action, the permission grid headers, the no-app-selected and no-device-selected messages, live-region announcement events, and About-screen information.

Run it on Windows with an interactive desktop:

```powershell
dotnet build .\src\DroidManager.App\DroidManager.App.csproj -c Release
dotnet test .\tests\DroidManager.Accessibility.Tests\DroidManager.Accessibility.Tests.csproj -c Release
```

These automated assertions complement, but do not replace, manual NVDA testing. See [accessibility requirements](docs/ACCESSIBILITY.md) and [accessibility test design](docs/ACCESSIBILITY-TESTING.md).

## Build on Windows

Install the **.NET 10 SDK**, then run:

```powershell
dotnet restore .\DroidManager.sln
dotnet test .\tests\DroidManager.Tests\DroidManager.Tests.csproj -c Release
dotnet build .\DroidManager.sln -c Release
dotnet run --project .\src\DroidManager.App\DroidManager.App.csproj
```

ADB must be installed separately and available on `PATH`, or in an Android SDK location detected by DroidManager. The application runs `adb devices -l` for discovery and only queries installed packages after the user selects an authorised device. It does not install, remove, disable, enable or otherwise change anything on the phone.

## APK backup layout

The intended default is:

```text
output/
└── moto-g55-5g/
    └── App name [com.example.app]/
        ├── base.apk
        ├── split_config.arm64_v8a.apk
        ├── split_config.en.apk
        ├── backup-info.txt
        ├── manifest.json
        └── checksums.sha256
```

APK installer backup is not app-data backup: it does not preserve private app data, accounts, login sessions or app settings.

## Safety

DroidManager will never apply community recommendations automatically. Core phone, Settings, System UI, accessibility, package installer, telephony, emergency, setup and update components will be protected by default. Every package change will require an explanation, a clear target device and explicit confirmation.

## Licence

The project licence has not yet been selected. A licence will be added before the first public release.

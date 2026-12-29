# DroidManager

**A native, accessible Android app and device manager for Windows.**

DroidManager connects to Android phones over ADB. Its priorities are app inventory, complete APK backup (including split APKs), reliable reinstall/restore, and cautious package management.

> **Status: early development.** The current application implements read-only ADB device discovery. It does not yet export APKs, restore apps or change packages. Do not use this preview to modify a device.

## Principles

- **No WebView2, Electron or browser shell.** The Windows interface uses native WPF controls.
- **NVDA-first.** Keyboard operation, meaningful names, predictable focus, accessible tables, progress announcements and real Windows UI Automation tests are release requirements.
- **Backup before change.** APK export and restore come before debloating.
- **Local-first.** Device inspection, APK files, manifests and history stay on the PC. No account, telemetry or cloud service is required.
- **Community data is advice, not authority.** Recommendation providers remain separate, with provenance and disagreements visible.
- **Free CI.** Public GitHub Actions uses standard Windows runners to test and publish x64 and ARM64 builds.

## Technology decision

DroidManager uses **C# / .NET 10 / WPF**. WPF provides native Windows controls and Windows UI Automation integration; it does not require WebView2.

The supplied reference projects informed the approach:

- [Taskmon](https://github.com/trypsynth/taskmon) is Zig/Win32. Its source shows how to add accessible descriptions to native controls using `IAccPropServices`. Its repository does not currently contain an automated test suite, so there are no Taskmon tests to transplant.
- [Paperback](https://github.com/trypsynth/paperback) is Rust/wxWidgets and contains real Windows UI Automation tests that launch the application and inspect controls and announcements. Its Windows build requires the WebView2 SDK, so we borrow its accessibility-testing approach, not its desktop stack.

Both reference repositories publish MIT licences. DroidManager's current UIA test is an original C# implementation of the same testing principle, not a copied test file. See [the technical decision](docs/TECHNICAL-DECISION.md).

## Planned features

| Area | Capability | Status |
|---|---|---|
| Device connection | Detect ADB, list devices and explain connection state | Implemented: first read-only version |
| Installed apps | Read-only package inventory and package details | Planned |
| APK backup | Export base APK and every installed split into a readable app folder | Planned |
| Backup manifest | Record package/version/device details and SHA-256 hashes | Planned |
| Restore | Verify backups and reinstall one APK or a complete split set | Planned |
| Backup library | Browse and search local backups without a connected phone | Planned |
| Debloat | Disable, uninstall for user, and restore where Android permits | Planned |
| Recommendations | Independent community database adapters | Planned |
| History | Local audit trail of scans, exports, installs and changes | Planned |

## Accessibility tests

The dedicated `DroidManager.Accessibility.Tests` project starts the real WPF application and checks its Windows UI Automation tree. The initial test checks the window and control names, keyboard focusability, tab names, data-grid headers, live-region settings and the live-region event raised when refreshing devices.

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

ADB must be installed separately and available on `PATH`, or selected in a future Settings page. The current preview runs only `adb devices -l`. It does not install, remove, disable, enable or otherwise change anything on the phone.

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

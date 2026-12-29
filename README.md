# DroidManager

**A native, accessible Android app and device manager for Windows.**

DroidManager connects to Android phones over ADB. Its priorities are app inventory, complete APK backup (including split APKs), reliable reinstall/restore, and cautious package management.

> **Status: early development.** The initial application implements read-only ADB device discovery. It does not yet export APKs, restore apps or change packages. Do not use this preview to modify a device.

## Principles

- **No WebView2, Electron or browser shell.** The Windows interface uses native WPF controls.
- **NVDA-first.** Keyboard operation, meaningful names, predictable focus, accessible tables, progress announcements and real Windows UI Automation tests are release requirements.
- **Backup before change.** APK export and restore come before debloating.
- **Local-first.** Device inspection, APK files, manifests and history stay on the PC. No account, telemetry or cloud service is required.
- **Community data is advice, not authority.** Recommendation providers remain separate, with provenance and disagreements visible.
- **Free CI.** Public GitHub Actions uses standard Windows runners to test and publish x64 and ARM64 builds.

## Technology decision

DroidManager is a Windows desktop application, so the UI uses **C# and WPF on .NET 10**. WPF uses Windows UI Automation and native Windows accessibility integration; it does not require WebView2.

The project reviewed two useful examples:

- [Taskmon](https://github.com/trypsynth/taskmon) demonstrates a compact Zig/Win32 application, including accessible-property annotations through `IAccPropServices`. Its low-level Win32 approach is useful reference material, but would require us to hand-build much of the interface and accessibility plumbing.
- [Paperback](https://github.com/trypsynth/paperback) demonstrates an accessibility-first Rust application and real Windows UI Automation tests. Its current Windows desktop build does, however, require the WebView2 SDK, which DroidManager explicitly avoids.

We will adopt Paperback's **test-the-actual-accessibility-tree** discipline, and Taskmon's attention to explicit accessible descriptions where standard controls are insufficient. The UI remains WPF rather than importing either project's desktop stack. See [the technical decision](docs/TECHNICAL-DECISION.md).

## Planned features

| Area | Capability | Status |
|---|---|---|
| Device connection | Detect ADB, list devices and explain connection state | Initial implementation |
| Installed apps | Read-only package inventory and package details | Planned |
| APK backup | Export base APK and every installed split into a readable app folder | Planned |
| Backup manifest | Record package/version/device details and SHA-256 hashes | Planned |
| Restore | Verify backups and reinstall one APK or a complete split set | Planned |
| Backup library | Browse and search local backups without a connected phone | Planned |
| Debloat | Disable, uninstall for user, and restore where Android permits | Planned |
| Recommendations | Independent community database adapters | Planned |
| History | Local audit trail of scans, exports, installs and changes | Planned |

See the [roadmap](docs/ROADMAP.md), [accessibility requirements](docs/ACCESSIBILITY.md), [backup format](docs/BACKUP-FORMAT.md), [recommendation sources](docs/RECOMMENDATION-DATABASES.md) and [safety model](docs/SAFETY-MODEL.md).

## Build on Windows

Install the **.NET 10 SDK**, then run these commands from the repository root:

```powershell
dotnet restore .\DroidManager.sln
dotnet test .\tests\DroidManager.Tests\DroidManager.Tests.csproj -c Release
dotnet build .\DroidManager.sln -c Release
dotnet run --project .\src\DroidManager.App\DroidManager.App.csproj
```

ADB must be installed separately and available on `PATH`, or selected in a future Settings page. The first preview runs only `adb devices -l`. It does not install, remove, disable, enable or otherwise change anything on the phone.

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

Original split filenames will be preserved where possible. A manifest and SHA-256 hashes will let Restore check that every expected file exists and belongs to the same backup. This is an **APK installer backup**, not an application-data backup: it does not preserve private app data, accounts, login sessions or app settings.

## Safety

DroidManager will never apply community recommendations automatically. Core phone, Settings, System UI, accessibility, package installer, telephony, emergency, setup and update components will be protected by default. Every package change will require an explanation, a clear target device and explicit confirmation.

## Licence

The repository is public, but no reuse licence has been selected yet. A licence will be added before the first public release.

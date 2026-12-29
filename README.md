# DroidManager

**A native, accessible Android app and device manager for Windows.**

DroidManager connects to Android phones over ADB. Its priorities are app inventory, complete APK backup (including split APKs), reliable reinstall/restore, and cautious package management.

> **Status: early development.** The current application supports read-only device discovery and installed-app inventory, plus a Permissions Explorer with narrowly gated, individually confirmed runtime-permission changes. APK backup, restore and package removal are not implemented. No stable GitHub Release has been published yet.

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
| Permissions | Read requested permissions, install-time and per-user runtime grant states, device-reported protection metadata, individually confirmed runtime grant/revoke, and user-operated special-access Settings routes | Implemented |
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

The report keeps three sources separate: permissions requested by the app, install-time grant records, and runtime grant records. Runtime entries include the Android user ID and any flags reported by Package Manager. A requested permission is not automatically treated as granted. A requested permission with no matching grant record is shown as **No grant entry reported**, not as denied.

DroidManager also reads the selected device's own permission catalogue using `pm list permissions -g -f`. The table shows the raw protection level and a plain-language protection type, permission group, current state, Android user, flags and a **Change readiness** explanation. Normal permissions are install-time grants; dangerous permissions are runtime permissions; signature and privileged permissions remain protected. Special protection modifiers such as `appop` are kept visible rather than being flattened into a generic category.

A permission row is eligible for a change only when Android reports all of the following: the app requested it; it is an ordinary `dangerous` runtime permission (no extra protection modifiers); its Android user is known; the grant state is known; the permission is not marked restricted; the app target SDK is at least 23; and no `SYSTEM_FIXED`, `POLICY_FIXED` or `USER_FIXED` flag blocks the operation. Only familiar user-state flags are accepted; any unrecognised permission flag is treated as a policy signal and blocks changes. Unknown or missing metadata means no change is offered. These are conservative eligibility checks, not a promise that every device policy or OEM implementation will accept the operation. Android documents the shell grant/revoke restrictions and protection-level model in its [ADB command reference](https://developer.android.com/tools/adb#pm) and [permission protection-level guide](https://developer.android.com/guide/topics/permissions/overview#protection-level).

For an eligible row, DroidManager re-reads the app and permission catalogue before showing an individual confirmation. The confirmation names the exact device, app, permission, Android user and requested action; Cancel is the default. It then runs one device-pinned `pm grant` or `pm revoke` command and reads the state back. The success message confirms Package Manager's reported grant bit only. AppOps or special app access may still prevent the protected feature from working, so this is not presented as a complete feature-access test. See Android's [AppOpsManager reference](https://developer.android.com/reference/android/app/AppOpsManager).

A separate **Open Android Settings for selected permission** action is offered only for an explicit allowlist of known special accesses: overlay access, modify system settings, install unknown apps, usage access, notification-policy access, all-files access, exact-alarm access and battery-optimisation exemptions. It opens the relevant Android Settings page; it never toggles the access. For several routes Android shows a general list and the user must choose the app there. Android 11 and later ignore package-specific data for overlay-permission intents, so DroidManager explains that the app must be selected on the phone. Settings activities may be absent on some OEM builds; failures are reported without substituting a different permission action. See Android's [Settings intent reference](https://developer.android.com/reference/android/provider/Settings) and [Android 11 overlay-access change](https://developer.android.com/about/versions/11/privacy/permissions#system-alert-window). <Cite refs={["turn322066search0","turn322066search8","turn777061search3","turn777061search0"]}/>

No bulk permission changes, signature/privileged grant/revoke actions, root operations or bypasses are offered.

## Updates and releases

Select **Check for updates** to query the GitHub Releases API. The app compares the release tag with its installed version and selects the exact package for the running Windows architecture:

- `DroidManager-win-x64.zip`
- `DroidManager-win-arm64.zip`

The download opens in the default browser. DroidManager does not silently download, replace or install itself. The updater uses only stable published releases; drafts and prereleases are not offered. A missing release is reported clearly.

Pushing a version tag such as `v0.1.0` starts the release workflow. It runs unit tests and Windows UI Automation tests, creates self-contained x64 and ARM64 ZIP packages, and attaches both to a GitHub Release. No release is created by ordinary commits to `main`.

The About screen shows the app version, developer, copyright year, current Windows architecture, repository link and licence status.

## Accessibility tests

The dedicated `DroidManager.Accessibility.Tests` project starts the real WPF application and checks its Windows UI Automation tree. It verifies accessible names, keyboard focusability, tab names, device and package table headers, the User apps and System apps tabs, the shared search field, the selected-app details control, the Permissions Explorer tab, its read, runtime-change and special-access Settings actions, keyboard reachability and no-selection messages, protection-level and permission-state grid headers including the special-access route, live-region announcement events, and About-screen information.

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

ADB must be installed separately and available on `PATH`, or in an Android SDK location detected by DroidManager. The application runs `adb devices -l` for discovery and only queries installed packages after the user selects an authorised device. APK installation, package removal and disabling are not implemented. The only device-changing action currently supported is an individually confirmed, tightly gated runtime permission grant or revoke as described above.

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

DroidManager will never apply community recommendations automatically. Core phone, Settings, System UI, accessibility, package installer, telephony, emergency, setup and update components will be protected by default. Future APK/package-management actions will require an explanation, a clear target device, explicit confirmation and a reversible plan. A durable local audit history for permission changes is not implemented yet.

## Licence

The project licence has not yet been selected. A licence will be added before the first public release.

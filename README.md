# DroidManager

**A native, accessible Android app and device manager for Windows.**

DroidManager connects to Android phones over ADB. Its priorities are app inventory, complete APK backup (including split APKs), reliable reinstall/restore, and cautious package management.

> **Status: early development.** The current application supports read-only device discovery and installed-app inventory, a Permissions Explorer with narrowly gated and individually confirmed runtime-permission changes, single-app APK-only export of the base APK plus reported split APKs, and explicitly confirmed uninstall of a user-installed app for the active Android user. Opt-in Advanced Mode now includes per-user system-package disable, enable, uninstall and restore attempts through Android Package Manager. Physical-device/OEM validation of APK pulling and system-package recovery remains outstanding. No stable GitHub Release has been published yet.

## Principles

- **No WebView2, Electron or browser shell.** The Windows interface uses native WPF controls.
- **NVDA-first.** Keyboard operation, meaningful names, predictable focus, one-item-at-a-time lists, progress announcements and real Windows UI Automation tests are release requirements.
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
| Installed apps | Read-only package inventory for one selected authorised device, User/System filters, shared local search, version details and a saved preference to show or hide package IDs | Implemented |
| Permissions | Read requested permissions, install-time and per-user runtime grant states, device-reported protection metadata, individually confirmed runtime grant/revoke, and user-operated special-access Settings routes | Implemented |
| APK backup | Export one selected app's base APK and every installed split into a readable app folder | Implemented; physical-device validation pending |
| Backup manifest | Record package/version/device details and SHA-256 hashes without storing the device serial by default | Implemented |
| Restore | Verify backups and reinstall one APK or a complete split set | Planned |
| Backup library | Browse and search local backups without a connected phone | Planned |
| App removal | Checked single/bulk user-app uninstall plus opt-in per-user system-package disable, enable, uninstall and install-existing restore | Implemented with typed confirmations and state verification; physical-device validation outstanding |
| Recommendations | Independent community database adapters | Planned |
| History | Local audit trail of scans, exports, installs and changes | Planned |

## Installed apps

Android sometimes returns only a label resource reference instead of human-readable text. DroidManager includes a small, embedded offline catalogue of common package IDs (AOSP, Google, Samsung, Motorola and popular third-party apps). It prefers Android's actual text label, then an exact catalogue match, then a clearly identified package-ID-derived fallback. Catalogue names are best-effort hints, not guaranteed official app names; an unknown ID remains visibly identified as an inferred label. The catalogue is local and requires no internet connection.


Open **Devices** and select one authorised device entry. Open **Installed apps** and choose **Load installed apps for selected device**. DroidManager runs read-only Package Manager queries, pins both commands to the selected serial with ADB's `-s` option, and displays package type, package name, APK path and Android UID.

The Devices screen has a checkbox-style active-device choice. Only one device can be checked at a time; checking another clears the previous choice. On Installed apps, each package has its own checkbox. Use Up/Down to move through the list and Space to check or uncheck an app; several apps can be checked for a bulk action. Changing the User/System category or search clears hidden checks, so bulk actions apply only to visible checked packages. Single-app details and actions require exactly one checked app. Use the **Show user apps** and **Show system apps** radio buttons to change category. **Ctrl+Tab** and **Ctrl+Shift+Tab** leave and return to the main sections even when focus is inside the app list.

The **Search installed Android apps** field filters the currently selected category by friendly name, package ID or Android UID. Searching is local against the loaded inventory; it does not send more commands to the phone. Each list item displays the friendly app name first and whether the name came from Android's plain-text label, DroidManager's best-effort offline catalogue or a package-derived fallback. By default, the exact package ID is shown beneath the friendly name. Open **Settings** and clear **Show Android package IDs in the installed-app list** to hide that line and omit the ID from the normal screen-reader item announcement; the friendly name and name-source information remain. Package IDs can still be searched when hidden. The setting is saved locally in `%LOCALAPPDATA%\DroidManager\settings.json`. App inventory is a selectable ListBox, not a table; each app is announced as one item instead of cell by cell. When Android provides a plain-text app label, DroidManager uses it. For common packages it uses an exact-match offline catalogue name, such as Safety Core, Switch Access or Carrier Wi-Fi. For other packages without a label, it derives readable words from the package ID and explicitly marks the name source as package-derived. When enabled, the exact package ID is shown in the item and its screen-reader summary; when hidden, package IDs remain searchable. App labels stored only as resources inside APK files are not yet decoded, so a derived name is not presented as an official Android label. All metadata queries are read-only and pinned to the inventory's selected device.

## Permissions Explorer

Load an app inventory for one authorised device, select an app in **Installed apps**, then open **Permissions Explorer** and choose **Read permissions for selected app**. DroidManager uses `adb -s <serial> shell dumpsys package <package>`, so the query is pinned to the device that supplied the inventory.

The report keeps three sources separate: permissions requested by the app, install-time grant records, and runtime grant records. Runtime entries include the Android user ID and any flags reported by Package Manager. A requested permission is not automatically treated as granted. A requested permission with no matching grant record is shown as **No grant entry reported**, not as denied.

DroidManager also reads the selected device's own permission catalogue using `pm list permissions -g -f`. The permission list presents one permission per selectable item. Each item includes its readable name, requested state, grant state and protection type; its help text supplies the group, Android user, flags, special-access route and **Change readiness** explanation. Normal permissions are install-time grants; dangerous permissions are runtime permissions; signature and privileged permissions remain protected. Special protection modifiers such as `appop` are kept visible rather than being flattened into a generic category.

A permission item is eligible for a change only when Android reports all of the following: the app requested it; it is an ordinary `dangerous` runtime permission (no extra protection modifiers); its Android user is known; the grant state is known; the permission is not marked restricted; the app target SDK is at least 23; and no `SYSTEM_FIXED`, `POLICY_FIXED` or `USER_FIXED` flag blocks the operation. Only familiar user-state flags are accepted; any unrecognised permission flag is treated as a policy signal and blocks changes. Unknown or missing metadata means no change is offered. These are conservative eligibility checks, not a promise that every device policy or OEM implementation will accept the operation. Android documents the shell grant/revoke restrictions and protection-level model in its [ADB command reference](https://developer.android.com/tools/adb#pm) and [permission protection-level guide](https://developer.android.com/guide/topics/permissions/overview#protection-level).

For an eligible item, DroidManager re-reads the app and permission catalogue before showing an individual confirmation. The confirmation names the exact device, app, permission, Android user and requested action; Cancel is the default. It then runs one device-pinned `pm grant` or `pm revoke` command and reads the state back. The success message confirms Package Manager's reported grant bit only. AppOps or special app access may still prevent the protected feature from working, so this is not presented as a complete feature-access test. See Android's [AppOpsManager reference](https://developer.android.com/reference/android/app/AppOpsManager).

A separate **Open Android Settings for selected permission** action is offered only for an explicit allowlist of known special accesses: overlay access, modify system settings, install unknown apps, usage access, notification-policy access, all-files access, exact-alarm access and battery-optimisation exemptions. It opens the relevant Android Settings page; it never toggles the access. For several routes Android shows a general list and the user must choose the app there. Android 11 and later ignore package-specific data for overlay-permission intents, so DroidManager explains that the app must be selected on the phone. Settings activities may be absent on some OEM builds; failures are reported without substituting a different permission action. See Android's [Settings intent reference](https://developer.android.com/reference/android/provider/Settings) and [Android 11 overlay-access change](https://developer.android.com/about/versions/11/privacy/permissions#system-alert-window). <Cite refs={["turn322066search0","turn322066search8","turn777061search3","turn777061search0"]}/>

No bulk permission changes, signature/privileged grant/revoke actions, root operations or bypasses are offered.

## Updates and releases

Select **Check for updates** to query the GitHub Releases API. The app compares the release tag with its installed version and selects the exact package for the running Windows architecture:

- `DroidManager-win-x64.zip`
- `DroidManager-win-arm64.zip`

The download opens in the default browser. Each architecture download is a portable ZIP containing exactly one self-contained `DroidManager.exe`: extract it to a folder and run that file. **There is no installer, MSI or background updater.** The EXE includes the .NET runtime and app dependencies. Android Platform-Tools (`adb.exe`) remains a separate dependency that must be installed on the PC. DroidManager does not silently download, replace or install itself. The updater uses only stable published releases; drafts and prereleases are not offered. A missing release is reported clearly. User settings are stored separately under `%LOCALAPPDATA%\DroidManager`, so they do not require write access to the extracted program folder.

Pushing a version tag such as `v0.1.0` starts the release workflow. It runs unit tests and Windows UI Automation tests, creates x64 and ARM64 ZIP packages containing one self-contained EXE each, and attaches both to a GitHub Release. No release is created by ordinary commits to `main`.

The About screen shows the app version, developer, copyright year, current Windows architecture, repository link and licence status.

## Accessibility tests

The dedicated `DroidManager.Accessibility.Tests` project starts the real WPF application and checks its Windows UI Automation tree. It verifies accessible names, keyboard focusability, tab names, device, app, permission and APK lists, one-item-at-a-time navigation help, the User apps and System apps filters, the shared search field, selected-app details, Permissions Explorer actions, and APK backup Inspect/Create/Cancel actions, keyboard reachability and no-selection messages, live-region announcement events, and About-screen information.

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

ADB must be installed separately and available on `PATH`, or in an Android SDK location detected by DroidManager. The application runs `adb devices -l` for discovery and only queries installed packages after the user selects an authorised device. APK export copies installer files only; APK installation is not implemented. User-app uninstall is scoped to the active Android user. Advanced Mode is opt-in and separately confirms system-package disable, enable, uninstall and restore attempts. Bulk operations are itemised and processed one package at a time. Runtime permission grant/revoke also remains individually confirmed and tightly gated.

## Uninstalling a user app

The **Uninstall one checked app** action requires exactly one checked app. The bulk action lists every checked package and requires a typed count-specific confirmation. System packages are available only when Advanced Mode is enabled; every system operation displays the severe warning again and requires typed confirmation.

Before any uninstall command is sent, DroidManager reads the active Android user with `am get-current-user`, queries that user's third-party package inventory, verifies the exact package is still present, and checks the version when Android reports one. The confirmation names the phone model, device serial, Android user ID, friendly app name and exact package ID. The user must explicitly choose Yes; No is the default. DroidManager then re-reads the active user and package inventory after confirmation before issuing the user-scoped `pm uninstall --user` command.

Uninstall removes the package for the named Android user and deletes that user's app data. Advanced Mode additionally offers per-user `disable-user`, `enable`, `uninstall --user` and `install-existing --user` commands for system packages. A system-package uninstall does not deliberately delete the protected system-partition copy. Restore asks Package Manager to make the existing system package available to the user again; it can work only while Android still has that package and supports the command. It does not restore private app data and is not guaranteed on every OEM build. Disabling or uninstalling an essential component can break functions or leave the phone unusable. Recovery may require a factory reset from Android Recovery (erasing personal data) or manufacturer firmware restoration. DroidManager cannot guarantee recovery. No root, remount, fastboot or system-partition modification is offered. See [Android's ADB package-manager reference](https://developer.android.com/tools/adb#pm) and [multi-user command guidance](https://source.android.com/docs/devices/admin/multi-user-testing).

## APK-only backup

Load an installed-app inventory for one authorised phone, select one app in User apps or System apps, then open APK backup. Choose Inspect APK set to read the base APK and every split APK reported by Android. The APK list presents one file per item, with the component and filename spoken first and the on-device source path in help text.

Choose Create APK backup and select a destination folder. DroidManager creates a device-model folder and an app folder without using the device serial in the path. It copies each APK with an explicit serial-pinned ADB pull command, checks that the installed APK list has not changed during the copy, calculates SHA-256 hashes, and writes manifest.json, backup-info.txt and checksums.sha256. The completed folder is published only after the files and metadata have been written. Existing app backup folders are not overwritten; a numbered folder is created instead.

Use Cancel backup to stop an active copy. Incomplete staging files are removed where possible and are never reported as a completed backup. A backup contains installer APK files only; it does not contain private app data, accounts, app settings, local databases or login sessions. Physical-device validation of APK pulls remains pending.

### Backup folder layout

```text
output/
└── <device-model>/
    └── App name [com.example.app]/
        ├── base.apk
        ├── split_config.arm64_v8a.apk
        ├── split_config.en.apk
        ├── backup-info.txt
        ├── manifest.json
        └── checksums.sha256
```

The default path and manifest omit the device serial number. This is an APK installer backup, not an app-data backup: private app data, accounts, login sessions and app settings are not preserved.

## Safety

DroidManager will never apply community recommendations automatically. Core phone, Settings, System UI, accessibility, package installer, telephony, emergency, setup and update components will be protected by default. Future APK/package-management actions will require an explanation, a clear target device, explicit confirmation and a reversible plan. A durable local audit history for permission changes is not implemented yet.

## Licence

The project licence has not yet been selected. A licence will be added before the first public release.

# Roadmap

The roadmap is staged so that device discovery and backup/restore are validated before debloating is introduced.

## P0 — Project foundation

- [x] Public repository and project principles.
- [x] Native WPF app shell; no WebView2 or browser runtime.
- [x] Read-only ADB device discovery.
- [x] Unit tests for parsing `adb devices -l` output.
- [x] Windows UI Automation test project and real-app accessibility tests.
- [x] Free GitHub Actions jobs for unit tests, UIA checks and x64/ARM64 preview artifacts.
- [x] Manual GitHub Releases update check with version comparison and architecture-specific downloads.
- [x] Accessible About window with version, developer and copyright details.
- [x] Tag-triggered GitHub Release workflow that packages self-contained x64 and ARM64 ZIP downloads.
- [x] CI passes for unit tests, UI Automation and both preview architectures.
- [ ] Complete manual NVDA test on Windows x64 and Windows ARM64.

## P1 — Device and package inventory

- [ ] ADB executable discovery and user-configurable path.
- [x] Select one authorised device for package queries; pass its serial explicitly to ADB.
- [x] Basic read-only package inventory: package name, APK path, UID and system/user classification.
- [ ] Package detail panel: resolved app label, installer and enabled state.
- [x] Read package version code in the inventory and fetch version name for one selected app.
- [x] Prefer Android's plain-text app label; use the bundled exact-match offline package-name catalogue or a clearly marked package-ID-derived fallback when Android supplies only a resource reference.
- [x] One keyboard-operable User/System filter pair with shared local search by friendly name, package ID or UID.
- [x] Saved Settings preference to show or hide package IDs in the list while retaining friendly names and package-ID search.
- [ ] Export inventory as JSON or accessible CSV.

## P1.5 — Permissions Explorer

- [x] Read selected-package permission information using a device-pinned `dumpsys package` query.
- [x] Show requested permissions separately from install-time and runtime grant records.
- [x] Show runtime grant state per Android user and expose reported grant flags.
- [x] Accessible Permissions Explorer with a live status message, protection-type explanations and one-item-at-a-time permission list.
- [x] Read the permission catalogue and expose protection levels, groups, labels and descriptions from the selected device.
- [x] Enforce conservative eligibility: app-requested, exact dangerous protection level, target SDK 23+, known Android user and grant state, not restricted, no fixed-policy flags, and only recognised routine state flags.
- [x] Offer one-at-a-time runtime grant/revoke with explicit confirmation, exact-device targeting, preflight refresh and post-action Package Manager read-back.
- [x] Add allowlisted, device-pinned routes to Android Settings for common special-access permissions; decisions remain user-operated on the phone.
- [ ] Validate grant/revoke behaviour against physical Android devices and OEM-specific permission policy.

## P2 — APK backup library

- [x] Read the selected app's installed APK paths with serial-pinned `pm path`; preserve base/split filenames and reject ambiguous or unsafe sets.
- [x] Export one selected app's base APK and every installed split APK using serial-pinned ADB pulls.
- [x] Use readable folders based on device model and app label/package; avoid serial numbers in folder names by default.
- [x] Preserve split names and record original source paths.
- [x] Write `manifest.json`, `backup-info.txt` and SHA-256 checksums.
- [x] Detect partial, empty, mismatched or changing APK sets and fail safely.
- [ ] Validate APK copying and backup contents on physical Android devices and OEM builds.
- [ ] Browse and search local backups without a connected phone.
- [x] Avoid storing device serial numbers in the default backup folder or manifest.

## P3 — Restore

- [ ] Validate manifest and all checksums before installation.
- [ ] Restore a single APK with `adb install`.
- [ ] Restore base + split APKs as one set with `adb install-multiple`.
- [ ] Detect package/version/signature/downgrade conflicts and explain them.
- [ ] Re-enable an existing disabled package.
- [ ] Restore a factory package for the current user with `install-existing` where supported.
- [ ] Report clearly that APK restore does not restore private app data or login state.

## P4 — Community recommendations

- [ ] Add independent source adapters for UAD-ng and other compatible lists.
- [ ] Preserve each provider's original classification, description, source URL, revision and licence.
- [ ] Show disagreements rather than hiding them behind a single score.
- [ ] Add a separate DroidManager risk overlay and a protected-package baseline.
- [ ] Cache downloaded data locally; manual refresh; no mandatory account or cloud service.

## P5 — Cautious package management

- [x] Record package state before every package-management change.
- [x] Disable and re-enable a system package for the selected Android user in opt-in Advanced Mode.
- [x] Uninstall user or system packages for the selected Android user, with fresh preflight and confirmation.
- [x] Attempt to restore an existing system package for the selected user with `install-existing`; verify whether Android restored it.
- [x] Keep an append-only local JSONL audit log with before/after state and result. An exportable change plan remains future work.
- [ ] Never automatically act on a recommendation.

## P6 — Release quality

- [ ] NVDA acceptance tests for every screen and workflow.
- [ ] Keyboard-only end-to-end tests.
- [ ] Windows x64 and ARM64 self-contained release builds.
- [ ] Offline behaviour and database provenance review.
- [ ] Documentation, threat model and release checklist.

# Device safety model

## Default posture

The default posture is inspection-first. Device discovery and package queries are read-only. Every command is pinned to the single checked authorised device and the active Android user ID. Runtime permission changes remain individually gated. User-app uninstall is separately confirmed. Advanced system-package management is off by default and requires explicit opt-in acknowledgement; each package action is separately warned, target-checked and verified after the command. Root, remount, fastboot and protected system-partition modifications are not implemented.

## Package management

- Advanced Mode is off by default and enabling it requires acknowledgement of the risk and recovery warning.
- Show the current Android user ID and package state (enabled, disabled or not installed for that user).
- Use Android Package Manager's per-user `disable-user`, `enable`, `uninstall --user` and `install-existing --user` commands; never use a global uninstall for these actions.
- An existing system package may be restored only if Package Manager can still see the system copy and the OEM build supports `install-existing`. Verify the new state by querying Package Manager again.
- System actions name the phone, full serial, Android user, action, friendly app name and exact package ID. A single action requires the exact package ID to be typed; a batch shows every target and requires a typed phrase.
- Bulk actions run one package at a time and stop at the first failed or unverified result. Never interpret an unverified partial batch as a complete success.
- System-package uninstall for one user does not itself remove the protected APK from the system partition. Do not claim that it can always be restored or that the device can always be recovered.
- Record before/after state and result in a local append-only JSONL history file. Store only a device serial suffix, not the full serial.
- The embedded package-name catalogue is a naming aid, not a safety classifier. Do not silently block actions based on catalogue guesses or claim that an unknown package is safe.
- Never automatically act on a recommendation.

## Permission inspection

- Keep manifest-requested permissions separate from install-time grants and runtime grants.
- Show runtime permission state per Android user, including Package Manager flags where reported.
- Do not infer that a requested permission is granted.
- Do not infer that a missing grant record means denied; report that Android did not provide a grant entry.
- Read the Android permission catalogue on the same selected device; show base protection type and retain additional protection modifiers such as `privileged` and `appop`.
- Offer changes only when the permission is requested by the selected app, has the exact protection level `dangerous`, has a known per-user grant state and Android user ID, is not marked restricted, the app target SDK is at least 23, and no `SYSTEM_FIXED`, `POLICY_FIXED` or `USER_FIXED` flag applies.
- Accept only known routine state flags (`USER_SET`, `USER_SENSITIVE_WHEN_GRANTED`, `USER_SENSITIVE_WHEN_DENIED`). Any additional or unrecognised flag requires manual review and blocks the change.
- Missing or unknown metadata means no change is offered. Treat the eligibility rule as conservative; do not try to bypass Android or OEM policy.
- Keep special app access and AppOps separate from ordinary runtime permission grant state.
- Open only explicit, allowlisted Android Settings intents for mapped special permissions. Unknown permissions receive no generic Settings fallback.
- Pin Settings launch commands to the inventory device with ADB `-s <serial>`.
- Opening Settings is navigation only. The user makes any access decision on the phone; report only that Settings launched, then ask the user to re-read the report.
- For each eligible change, re-read state before confirmation, show the exact device/app/permission/user/action, default confirmation to No, execute one serial-pinned command, and re-read the Package Manager state. A verified grant bit is not proof the app's protected feature will work if AppOps or special access still blocks it.

## Requirements before APK/package-management actions are implemented

The following requirements apply to future APK restore, disable, uninstall and other package-management actions. The current runtime permission workflow does not yet have a durable local audit history.

- Explicitly select the target device whenever more than one device is connected.
- Display the device model and serial suffix before a consequential action.
- Show the application label and exact package ID.
- Explain the action in plain language and identify its known restore path.
- Require a separate confirmation for each app or a clearly itemised batch plan.
- Store a local before/after record for every operation.
- Never automatically execute community recommendations.
- Never use root, exploits, hidden APIs or undocumented commands to bypass Android protections.
- Protect core system, settings, system UI, launcher/setup, permission controller, package installer, telephony, emergency, accessibility, input-method, backup and update components by default.
- Treat unknown or conflicting entries as **Review required**, not safe to remove.

## APK source discovery and export

- Discover the selected package's installer APK set using `pm path` on the explicitly selected device with `adb -s <serial>`.
- Preserve the base and split APK source paths; require exactly one `base.apk`.
- Reject relative paths, traversal segments, non-APK entries, duplicate paths and Windows filename collisions rather than guessing.
- Pull each reported file using a separate argument to `adb -s <serial> pull`; never interpolate package names or remote paths into a shell command.
- Use a private staging directory and publish the final backup folder only after every APK has been copied, the remote APK set has been rechecked, and the manifest plus checksums have been written.
- Recheck device and app selection between transfers. Re-read the app version code and version name before and after the copy, and re-read the installed APK path list. If any of these change, fail the export rather than combining APKs from different app versions.
- Never overwrite an existing app backup folder. Create a numbered sibling folder instead.
- Remove incomplete staging files on failure or cancellation where possible. A leftover `.partial` folder is not a backup and must not be offered to restore.
- Do not store the device serial in the default folder name or manifest.
- APK-only export does not read app-private data, accounts, databases, settings or login sessions.

## Backup and restore limits

APK backup saves installer files, not app-private data. Restoring an APK does not restore accounts, local databases, files in protected app storage or login state. A successful APK export must include the base APK and every required installed split. A partial export must be marked failed and must not be offered as a complete restore point.

## ADB process execution

- Resolve `adb.exe` from an explicit user setting, Android SDK environment variables or `PATH`.
- Pass each command argument separately through `ProcessStartInfo.ArgumentList`; never concatenate untrusted values into a shell command.
- Package queries and Settings launches must pin the selected device using ADB's `-s` argument; never rely on whichever device ADB happens to choose.
- For special access, use only an allowlisted Android intent. Pass a package URI only for routes whose Android API documents it.
- Apply timeouts and cancellation.
- Capture stdout and stderr separately.
- Do not log private APK contents or unnecessary device identifiers.


## Uninstall scope

DroidManager's initial uninstall action is limited to an app that Android reports as a third-party/user-installed package. It resolves the active Android user, confirms exact device serial and package ID, rechecks the package after confirmation, and invokes Package Manager with `--user <id>`. System packages, bulk removal and root-assisted changes are not included. The operation removes the app's data for that user and cannot be undone by DroidManager.

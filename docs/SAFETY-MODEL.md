# Device safety model

## Default posture

The application is read-only. It may invoke `adb devices -l` to discover devices and, after the user explicitly selects an authorised device, use `adb -s <serial> shell pm list packages` to read package inventory. It does not install, uninstall, disable, enable, push, pull or change packages.

## Requirements before package changes are implemented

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

## Backup and restore limits

APK backup saves installer files, not app-private data. Restoring an APK does not restore accounts, local databases, files in protected app storage or login state. A successful APK export must include the base APK and every required installed split. A partial export must be marked failed and must not be offered as a complete restore point.

## ADB process execution

- Resolve `adb.exe` from an explicit user setting, Android SDK environment variables or `PATH`.
- Pass each command argument separately through `ProcessStartInfo.ArgumentList`; never concatenate untrusted values into a shell command.
- Package queries must pin the selected device using ADB's `-s` argument; never rely on whichever device ADB happens to choose.
- Apply timeouts and cancellation.
- Capture stdout and stderr separately.
- Do not log private APK contents or unnecessary device identifiers.

# Windows accessibility test design

## Why these tests exist

Paperback demonstrates an important discipline: launch the actual Windows app and inspect what UI Automation exposes instead of testing only the source markup or view model. DroidManager applies the same principle in C# so the tests can exercise the real WPF accessibility peers.

Taskmon is another useful reference for explicit accessible descriptions on native Windows controls. Its current source tree does not contain a test suite to copy.

## Current automated test

`MainWindowAccessibilityTests` launches the built `DroidManager.exe` and checks:

- The main window's accessible name and control type.
- Named, keyboard-focusable buttons for refresh, update checking, About and installed-app loading.
- A named, focusable tabs control and the accessible name/role of every tab.
- The connected-device ListBox's accessible name, role, Up/Down help and concise item names with full device details in help text.
- One read-only installed-app ListBox with accessible list-item names and help text; it is not a spreadsheet-style grid.
- User apps and System apps radio filters, with checked-state and keyboard-focus assertions.
- Real Ctrl+Tab and Ctrl+Shift+Tab key presses from inside the app list, verifying that the user can leave and return to the main sections.
- A keyboard-focusable search field with a clear help text explaining that it filters the current category by friendly name, package ID or UID.
- The Settings button and its Settings dialog, including the accessible package-ID checkbox, keyboard toggle operation and Cancel action.
- A keyboard-reachable selected-app details button at all times; activating it without a selected row announces that an app must be selected, and successful or failed reads are reported through a polite status region.
- A Permissions Explorer tab with keyboard-reachable read, runtime-change and special-access Settings actions; invoking these without an app announces how to proceed. Its ListBox presents one permission per item: the spoken summary identifies the permission, requested state, grant state and protection type; item help exposes protection level, group, Settings route, Android user, flags, description and change-readiness reason.
- An APK backup tab with keyboard-reachable Inspect, Create and Cancel actions; invoking Inspect or Create without an app announces how to proceed. Its ListBox presents one APK per item, with component and filename in the item name and the Android source path in help text.
- A clear status message when the user requests an inventory without selecting a device.
- A UI Automation `LiveRegionChanged` event after the refresh button is invoked.
- The About window's accessible name, developer, copyright, version and close control.

The test is Windows-only and requires an interactive desktop. It is run in its own GitHub Actions job, separate from parser/unit tests and artifact publishing.

## Growth plan

As features are added, write UIA tests for the user-visible workflow:

1. Device inventory: one-item navigation, selected device, offline/unauthorised states and refresh focus retention.
2. Installed-app inventory: one app list, User apps and System apps radio filters, friendly list-item names, exact package IDs, Up/Down navigation, shared accessible search, app detail labels, version/installer information and refresh announcement.
3. Permissions Explorer: distinguish requested from granted permissions, expose device-reported protection types and per-user runtime state; test the accessible special-access Settings button, allowlist-only routes, no-app/no-row announcements and the no-change launch message. Test grant/revoke confirmation and post-change read-back with a controlled Android test device.
4. APK export: app selection, base/split file list, progress announcement for each copied file, cancel behaviour, completion summary, safe staging cleanup and actionable errors.
5. Backup library: browse by device/app, read package/version details, open a folder and navigate entirely by keyboard.
6. Restore: identify target phone and app, list all split APKs, announce preflight results, confirmation, progress and final result.
7. Debloat: expose provider source/disagreement, mark protected packages, explain exact action and undo path, and make Cancel the safe default.
8. History: read action, target, timestamp and result in a properly labelled list.

Do not assert only that controls exist. Assert the semantic information NVDA depends on: names, roles, descriptions, states, relationships, item context, focus, and event announcements.

## Manual NVDA pass

After automated UIA tests pass, a human tester must still verify speech and practical navigation using NVDA on a real Windows session. Automated tests cannot fully judge whether announcements are understandable, timely or excessively verbose.

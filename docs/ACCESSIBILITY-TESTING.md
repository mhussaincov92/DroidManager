# Windows accessibility test design

## Why these tests exist

Paperback demonstrates an important discipline: launch the actual Windows app and inspect what UI Automation exposes instead of testing only the source markup or view model. DroidManager applies the same principle in C# so the tests can exercise the real WPF accessibility peers.

Taskmon is another useful reference for explicit accessible descriptions on native Windows controls. Its current source tree does not contain a test suite to copy.

## Current automated test

`MainWindowAccessibilityTests` launches the built `DroidManager.exe` and checks:

- The main window's accessible name and control type.
- Named, keyboard-focusable buttons for refresh, update checking and About.
- A named, focusable tabs control and the accessible name/role of every tab.
- The connected-device grid's accessible name, role and help text.
- The names of all four data-grid column headers.
- A UI Automation live-region announcement event when the connection status changes.
- A UI Automation `LiveRegionChanged` event after the refresh button is invoked.
- The About window's accessible name, developer, copyright, version and close control.

The test is Windows-only and requires an interactive desktop. It is run in its own GitHub Actions job, separate from parser/unit tests and artifact publishing.

## Growth plan

As features are added, write UIA tests for the user-visible workflow:

1. Device inventory: row/column semantics, selected device, offline/unauthorised states and refresh focus retention.
2. APK export: app selection, base/split file list, progress announcement, completion summary and actionable errors.
3. Backup library: browse by device/app, read package/version details, open a folder and navigate entirely by keyboard.
4. Restore: identify target phone and app, list all split APKs, announce preflight results, confirmation, progress and final result.
5. Debloat: expose provider source/disagreement, mark protected packages, explain exact action and undo path, and make Cancel the safe default.
6. History: read action, target, timestamp and result in a properly labelled table.

Do not assert only that controls exist. Assert the semantic information NVDA depends on: names, roles, descriptions, states, relationships, header context, focus, and event announcements.

## Manual NVDA pass

After automated UIA tests pass, a human tester must still verify speech and practical navigation using NVDA on a real Windows session. Automated tests cannot fully judge whether announcements are understandable, timely or excessively verbose.

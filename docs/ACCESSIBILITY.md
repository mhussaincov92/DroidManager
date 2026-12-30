# Accessibility requirements

Accessibility is a release requirement, not a later enhancement.

## NVDA and Windows UI Automation

- Every interactive control has an accurate, useful accessible name.
- Labels are programmatically associated with their inputs.
- Tab order follows the visual and task order; focus is visible and never lost after refreshes.
- All actions are possible from the keyboard. No hover-only actions or mouse-only context menus.
- Lists announce one friendly item name at a time with useful secondary details. Avoid spreadsheet-style app tables when the task is selecting an app. Data-item names must never fall back to verbose object/record dumps; provide concise friendly names and exact identifiers separately. Respect the user's option to hide package IDs from both the visible app list and its normal row announcement.
- Status, progress, errors and completion are announced without forcing focus to move.
- Dialogs identify their purpose and provide explicit Cancel and confirmation actions.
- Destructive confirmations state the app name, package ID, target device and exact operation.
- Do not rely on colour, icons or position alone to communicate meaning.
- Support Windows high-contrast themes, text scaling and sensible resizing.
- Prefer standard WPF controls; isolate custom UI Automation code where it is genuinely necessary.

## Automated checks

The initial Windows UI Automation integration test is now part of the repository. It launches the real WPF application and verifies:

- Main window name and role.
- Refresh button name, role, keyboard focusability and help text.
- Section control and all tab names/roles/focusability.
- Device list name, role, Up/Down keyboard help and one-item summaries.
- Polite live-region settings for connection and application status.
- A live-region change event when the refresh action updates connection status.
- The Settings dialog exposes a named, keyboard-focusable checkbox for showing or hiding Android package IDs; Cancel discards a temporary change.

The test source lives in `tests/DroidManager.Accessibility.Tests`. CI runs it on a Windows desktop runner. A green automated test is necessary but not sufficient.

## Required manual NVDA test passes

1. Launch the app, identify the window and navigate the full interface using Tab, Shift+Tab, arrows and Ctrl+Tab/Ctrl+Shift+Tab. Confirm that focus can leave the installed-app list.
2. Detect a connected device and hear the updated status announcement.
3. Review the device list with NVDA and identify serial/state/model without ambiguous columns.
4. In Installed apps, use the User apps and System apps radio buttons; confirm that the same list updates, Up/Down moves between apps, and Ctrl+Tab always leaves it. Listen to several friendly row names and their exact package IDs.
4. Open Settings, toggle package-ID display, save, and confirm that friendly app names remain while package IDs appear or disappear from both the list and the normal row announcement. Confirm that package IDs remain searchable while hidden.
5. Open Permissions Explorer, select a permission item and hear its protection type, current state, Android user, change-readiness reason and any mapped Settings route.
6. For a mapped special permission, use the Settings action by keyboard and hear that it only opens Android Settings; make no change during the first test, return to DroidManager and reload the report.
6. Use a controlled test app/device to verify the runtime-permission confirmation reads the exact device, app, permission, user and effect; test Cancel, then verify an approved test change is re-read and accurately announced.
7. Confirm the app explains that Package Manager grant state does not guarantee AppOps or special app access.
7. Open APK backup, inspect the selected app's base and split APK list, choose a destination folder and export using keyboard only; hear each file's progress, completion and errors. Test Cancel during a copy when a physical test app is available.
8. Browse a backup folder and inspect package/version/files using NVDA.
9. Restore a single APK and a split APK set; hear the target device and exact app name before confirmation.
10. Cancel every confirmation safely.
11. Check at 200% Windows text scaling and high contrast.

The preview now includes installed-app inventory, a guarded runtime-permission workflow, and single-app APK-only export with a manifest and SHA-256 checksums. Physical-device validation of permission actions and APK pulls remains outstanding; restore and package-management checks remain mandatory when those features are implemented.

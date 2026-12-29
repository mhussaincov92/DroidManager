# Accessibility requirements

Accessibility is a release requirement, not a later enhancement.

## NVDA and Windows UI Automation

- Every interactive control has an accurate, useful accessible name.
- Labels are programmatically associated with their inputs.
- Tab order follows the visual and task order; focus is visible and never lost after refreshes.
- All actions are possible from the keyboard. No hover-only actions or mouse-only context menus.
- Tables expose headers, row/column context, selection state and useful cell values.
- Status, progress, errors and completion are announced without forcing focus to move.
- Dialogs identify their purpose and provide explicit Cancel and confirmation actions.
- Destructive confirmations state the app name, package ID, target device and exact operation.
- Do not rely on colour, icons or position alone to communicate meaning.
- Support Windows high-contrast themes, text scaling and sensible resizing.
- Avoid custom controls unless native WPF controls cannot meet the requirement.

## Required manual test passes

1. Launch, identify the window and navigate the full interface using Tab, Shift+Tab, arrows and standard shortcuts.
2. Detect a connected device and hear the updated status announcement.
3. Review the device list with NVDA and identify serial/state/model without ambiguous columns.
4. Complete APK export using keyboard only; hear progress, completion and errors.
5. Browse a backup folder and inspect package/version/files using NVDA.
6. Restore a single APK and a split APK set; hear the target device and exact app name before confirmation.
7. Cancel every confirmation safely.
8. Check at 200% Windows text scaling and high contrast.

The current preview only implements device discovery. The remaining workflows are future acceptance requirements.

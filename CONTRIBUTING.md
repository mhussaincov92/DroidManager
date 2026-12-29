# Contributing to DroidManager

Thanks for taking an interest. DroidManager is an early-stage, accessibility-first Windows project. Correctness, safe device handling and screen-reader usability matter more than feature count.

## Development rules

1. Keep changes small enough to review and test independently.
2. Do not add WebView2, Electron, browser UI frameworks or telemetry.
3. Do not make destructive ADB operations the default path.
4. Never execute ADB arguments through `cmd.exe`, PowerShell or a shell-concatenated command string. Use `ProcessStartInfo.ArgumentList` and validate device/package identifiers.
5. Do not bundle a community package list without checking its licence, attribution requirements, update mechanism and source provenance.
6. Every user-visible control needs a meaningful accessible name and keyboard operation.
7. Test with NVDA. A successful compile is not an accessibility test.
8. Do not claim APK backup includes app-private data; it does not.

## Suggested change workflow

- Open an issue describing the problem or feature.
- Keep one focused change per pull request where practical.
- Include tests and manual verification steps.
- For UI changes, describe the NVDA keyboard path and what NVDA announces.
- For ADB changes, include example command arguments and demonstrate that the operation is read-only or explicitly confirmed.

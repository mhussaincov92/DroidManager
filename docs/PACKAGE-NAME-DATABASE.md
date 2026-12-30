# Offline package-name database

DroidManager includes a local JSON catalogue embedded in the Core assembly. It is available offline and requires no network access, account, telemetry or database server.

## How names are chosen

1. A readable plain-text label supplied by Android is always used first.
2. If Android only supplies a resource reference or no label, DroidManager tries an exact, case-insensitive package-ID match in `src/DroidManager.Core/PackageLabels.json`.
3. If there is no exact match, DroidManager derives a best-effort readable phrase from the package ID and labels it as package-ID-derived.

The catalogue is deliberately exact-match only. It does not guess based on partial package prefixes. Its names are helpful hints, not official Android labels; names can vary by manufacturer, Android version, region and app release.

## Updating the catalogue

Add an exact package identifier and friendly label to the `entries` object in `PackageLabels.json`. Keep package IDs unique and labels short. Add or update a unit test for important mappings. The catalogue is embedded in the application, so a new DroidManager build includes the updated names and works offline.

The database is maintained by DroidManager and is not copied from a third-party debloating or recommendation list. Package-name matches do not imply that an app is safe to remove.

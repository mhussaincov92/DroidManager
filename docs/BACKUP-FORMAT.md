# APK backup format

DroidManager exports one selected app at a time. It reads the app version details and base/split APK paths, copies each file using a serial-pinned ADB pull, then re-reads the version code, version name and installed APK file set. If those change, export fails. On success it writes a complete versioned manifest, a human-readable information file and SHA-256 checksums. The final backup folder is published only after those steps succeed. Physical-device validation remains pending.

## Folder layout

```text
output/
└── <device-alias>/
    └── <safe-app-name> [<package-id>]/
        ├── base.apk
        ├── split_config.arm64_v8a.apk
        ├── split_config.en.apk
        ├── backup-info.txt
        ├── manifest.json
        └── checksums.sha256
```

`<device-alias>` is a user-editable folder name such as `moto-g55-5g`. Serial numbers should not be embedded in directory names by default. App names and package IDs must be sanitised for Windows filesystem rules while preserving the original values in the manifest.

## Manifest fields

The manifest records:

- Format identifier and format version.
- Export timestamp in UTC.
- App label and package ID.
- Version name and version code where available.
- Device alias, manufacturer, model, Android release and SDK level where available.
- Every APK filename, its original on-device path, role (`base` or `split`), size and SHA-256 digest.
- Whether the set was completely exported and verified.
- The device serial number is intentionally omitted by default.
- DroidManager version that created the backup.

## Restore rules

- Parse the manifest as data; never execute content from it.
- Reject path traversal, unexpected paths and duplicate filenames.
- Verify every file exists and its size/hash matches before installation.
- Require one base APK for a split set.
- Install a split set together with `adb install-multiple`.
- Do not silently downgrade or uninstall an existing version to force a restore.
- Explain signature conflicts and Android-version/ABI incompatibilities.
- Keep the original backup unchanged after a restore attempt.

## What this backup is not

This is an **APK installer backup**. It does not contain private app data, accounts, passwords, login sessions, app databases or the contents of protected app storage. Android backup/transfer support is a separate capability and must not be implied by APK export.

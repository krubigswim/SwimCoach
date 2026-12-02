# SwimCoach

SwimCoach is a .NET MAUI application. Android ad-hoc updates are distributed through GitHub Releases.

## Smart Auto Update

At app launch, Android checks `latest.json` from this repository. If a newer `versionCode` exists, the user can choose **Update Now** or **Later**. The APK is downloaded to the app cache, its SHA-256 is verified, and Android's package installer is opened. Android still requires the user to confirm installation and may ask to allow installs from SwimCoach.

If the device is offline or GitHub cannot be reached, the update check is skipped and the app continues to open normally.

## Required GitHub Actions secrets

In GitHub, open **Settings → Secrets and variables → Actions → New repository secret** and add:

- `ANDROID_KEYSTORE_BASE64`: Base64 contents of the existing Xamarin debug keystore.
- `ANDROID_KEYSTORE_PASSWORD`: keystore password (the standard Xamarin debug keystore commonly uses `android`; confirm locally).
- `ANDROID_KEY_ALIAS`: key alias (commonly `androiddebugkey`; confirm locally).
- `ANDROID_KEY_PASSWORD`: key password (commonly `android`; confirm locally).

Do not commit the keystore or passwords to this repository.

To copy the existing keystore as Base64 on Windows PowerShell:

```powershell
$ks = "$env:LOCALAPPDATA\Xamarin\Mono for Android\debug.keystore"
[Convert]::ToBase64String([IO.File]::ReadAllBytes($ks)) | Set-Clipboard
```

Paste the clipboard value into the `ANDROID_KEYSTORE_BASE64` secret. Do not paste it into chat, issues, commits, or source files.

## Publishing

The workflow `.github/workflows/android-release.yml` builds the `net10.0-android` `android-arm64` APK, signs it using the configured key, publishes `SwimCoach.apk` as a GitHub Release asset, calculates SHA-256, and updates `latest.json`.

For each future app release, increase both values in `SwimCoach.csproj`:
- `ApplicationDisplayVersion` (user-facing version)
- `ApplicationVersion` (integer Android version code; must always increase)

Then update the matching version values and release tag in the workflow and `latest.json` generation step.

## Signing compatibility warning

The existing v1.3 APK fingerprint was matched against the local Xamarin debug keystore. Keep this keystore backed up securely and use this exact keystore for every APK update. A different signing certificate will not update the existing installation. This debug certificate is suitable only to preserve compatibility with the already distributed debug-signed app; for a future production migration, plan a separate user-data migration path before changing certificates.


## Isolated end-to-end updater test

This branch is a test-only channel. Its app checks:
`https://raw.githubusercontent.com/krubigswim/SwimCoach/test/autoupdate-e2e/latest-test.json`

It does not read or modify the production `main/latest.json`. The test APK is expected at:
`https://raw.githubusercontent.com/krubigswim/SwimCoach/test/autoupdate-e2e/test-assets/SwimCoach-v1.9.2-test.apk`

The test APK must be signed with the existing SwimCoach certificate. Do not merge this branch into main or publish a production release. After testing, the test branch and test APK can be removed.

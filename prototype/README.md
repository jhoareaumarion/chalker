# Throwaway prototype of #1059

A local app: SQLite on the phone, an encrypted backup, and a rest timer that goes on with the phone locked. It answers questions for the ADR (#1056). **None of it is merged or kept**, and it only holds made-up data.

- `app/src/`: the web part (TypeScript, no framework). The style is the site's own, copied by `copy-design.mjs`.
- `app/android/app/src/main/java/`: the native part (Kotlin): the timer, its notification, and the file saved where the athlete chooses.

## Build

Needs Node 24 or later, a JDK 21 and the Android SDK (platform 37).

```sh
cd app && npm ci && npm run build
cd android && PROTO_KEYSTORE=<path> bash ./gradlew -Pcode=<version code> assembleDebug
```

`PROTO_KEYSTORE` is a debug key kept outside git. Two APKs signed with different keys do not update each other: Android asks to uninstall first, which erases the data.

## Shortcuts that the real app must not take

- The recovery key lies in the page's storage, not in the Android Keystore.
- A debug build: the page can be inspected over USB.
- The timer uses the phone's clock: changing the time during a rest moves its end.

# Throwaway prototype of #1059

A local app: SQLite on the phone, an encrypted backup, and a rest timer that goes on with the phone locked. It answers questions for the ADR (#1056). **None of it is merged or kept**, and it only holds made-up data.

- `app/src/`: the web part (TypeScript, no framework). The style is the site's own, copied by `copy-design.mjs`.
- `app/android/app/src/main/java/`: the native part (Kotlin): the timer, its notification, and the file saved where the athlete chooses.

## Connexions (#1060)

Reads Polar and Withings straight from the phone, with a test application whose id and secret the athlete types in. Nothing runs on a server.

- `Links.kt`: sign-in, renewal, reading and the report, without Android, so `LinksTest.kt` covers it with made-up answers.
- `SignInService.kt`: listens on `127.0.0.1:5000` during a sign-in only, because the browser comes back to `http://localhost:5000/...`. In the foreground, or Android freezes the app behind the browser.
- `Vault.kt`: secrets and tokens, sealed by a key of the Android Keystore.

The real app must not do this: its secret belongs to the relay, and Withings keeps an application with a localhost address for development.

On Android 17 an emulator without a window stops its own display service in a loop. It holds with `-gpu swiftshader -feature GLDirectMem,GLDMA,GLDMA2,HasSharedSlotsHostMemoryAllocator`.

## Build

Needs Node 24 or later, a JDK 21 and the Android SDK (platform 37).

```sh
cd app && npm ci && npm run build
cd android && PROTO_KEYSTORE=<path> bash ./gradlew -Pcode=<version code> testDebugUnitTest assembleDebug
```

`PROTO_KEYSTORE` is a debug key kept outside git. Two APKs signed with different keys do not update each other: Android asks to uninstall first, which erases the data.

## Shortcuts that the real app must not take

- The recovery key lies in the page's storage, not in the Android Keystore.
- A debug build: the page can be inspected over USB.
- The timer uses the phone's clock: changing the time during a rest moves its end.

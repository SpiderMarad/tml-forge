# Android Setup (tML-Pocket-Launcher)

Because Android isolates apps from directly reading another app's media playback, `MediaBridgeService.kt` uses Android's official `NotificationListenerService` + `MediaSessionManager` API to read **any** background music app (Spotify, YouTube Music, Poweramp, Musicolet, Samsung Music, browsers, local players) and expose it locally at `http://127.0.0.1:41234/now-playing`.

## Option A — Standalone Companion APK (No Launcher Fork Required)
1. Create a minimal Android Studio Kotlin project (`minSdk = 24`, `targetSdk = 34`, package `com.floatinglyrics.bridge`).
2. Drop `AndroidManifest.xml`, `MainActivity.kt`, and `MediaBridgeService.kt` into `app/src/main/`.
3. Build & install the APK on your phone.
4. Open the app once and grant **Notification Access** so Android allows `MediaSessionManager.getActiveSessions()`.
5. Open `tML-Pocket-Launcher`, import `FloatingLyrics/` in Studio, build the mod, enable it, and play!

## Option B — Integrate Directly Into `tML-Pocket-Launcher`
1. Copy `MediaBridgeService.kt` into `tML-Pocket-Launcher-0.2.2.1/android/app/src/main/java/app/com/tmlpocket/core/platform/` (updating the `package` declaration).
2. Add the `<service android:name="app.com.tmlpocket.core.platform.MediaBridgeService" ... />` entry from `AndroidManifest.xml` into `tML-Pocket-Launcher`'s `AndroidManifest.xml`.
3. Add a button in launcher settings that opens `Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS`.

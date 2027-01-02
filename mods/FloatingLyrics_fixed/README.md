# Floating Lyrics — tModLoader Mod (PC & Mobile)

Cross-platform client-side tModLoader 1.4.4 (`net8.0`) mod that displays floating, time-synced lyrics for any background music player (Spotify, YouTube/browsers, Apple Music, VLC, foobar2000, Poweramp, local players) on **Windows, Linux, macOS, and Android (`tML-Pocket-Launcher`)**.

## Folder Layout
- `FloatingLyrics/` — Complete tModLoader mod source project (ready to build on PC or in `tML-Pocket-Launcher` Studio).
- `Bridges/Windows/` — Zero-install PowerShell SMTC bridge (`Start-FloatingLyricsBridge.bat`).
- `Bridges/Linux/` — MPRIS2 Python bridge (`linux_mpris_bridge.py`).
- `Bridges/macOS/` — macOS `nowplaying-cli` / AppleScript bridge (`macos_bridge.py`).
- `Bridges/Android/` — Android Kotlin `NotificationListenerService` bridge (`MediaBridgeService.kt`).
- `Bridges/TestMock/` — Instant Python test server (`mock_bridge.py`).

## How to Build the Mod
### On PC (Windows / Linux / macOS)
1. Copy the `FloatingLyrics` folder into your tModLoader `ModSources` directory:
   - Windows: `%USERPROFILE%\Documents\My Games\Terraria\tModLoader\ModSources\FloatingLyrics`
   - Linux: `~/.local/share/Terraria/tModLoader/ModSources/FloatingLyrics`
   - macOS: `~/Library/Application Support/Terraria/tModLoader/ModSources/FloatingLyrics`
2. Open tModLoader -> **Workshop -> Develop Mods -> Build + Reload** on `FloatingLyrics`.

### On Mobile (`tML-Pocket-Launcher`)
1. Extract the `FloatingLyrics` folder onto your device storage.
2. Open **tML-Pocket-Launcher -> Studio -> Import Project** and select the `FloatingLyrics` folder (containing `build.txt`).
3. Tap **Build**, then enable **Floating Lyrics** in your mod list.

## How to Run the Media Bridge
- **Windows:** Double-click `Bridges/Windows/Start-FloatingLyricsBridge.bat` before launching Terraria.
- **Linux:** Install `playerctl` and run `python3 Bridges/Linux/linux_mpris_bridge.py`.
- **macOS:** Run `python3 Bridges/macOS/macos_bridge.py` (optionally `brew install nowplaying-cli` for browsers/VLC).
- **Android:** Follow `Bridges/Android/README_ANDROID.md`.
- **Quick Test Anywhere:** Type `/lyrics test` in Terraria chat (no bridge required), or run `python3 Bridges/TestMock/mock_bridge.py` to test live LRCLIB fetching.

## Offline / Custom Local Lyrics
Drop `.lrc` files into `<Terraria SavePath>/FloatingLyrics/Local/` named either:
- `Artist - Title.lrc`
- `Title.lrc`

The mod always checks your local `.lrc` folder before querying `lrclib.net`.

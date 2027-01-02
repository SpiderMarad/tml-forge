#!/usr/bin/env python3
"""
macOS Media Bridge for Floating Lyrics (tModLoader).
Uses AppleScript for Spotify & Apple Music out-of-the-box, or `nowplaying-cli` if installed
(for YouTube/browsers/VLC/local players).
"""

import json
import shutil
import subprocess
import time
from http.server import BaseHTTPRequestHandler, HTTPServer

PORT = 41234


def query_nowplaying_cli():
    if not shutil.which("nowplaying-cli"):
        return None
    try:
        out = subprocess.check_output(
            ["nowplaying-cli", "get", "title", "artist", "album", "duration", "elapsedTime", "playbackRate"],
            stderr=subprocess.DEVNULL,
            text=True,
            timeout=1.0,
        ).splitlines()
        if len(out) < 6 or out[0] in ("", "null"):
            return None
        title = out[0]
        artist = "" if out[1] == "null" else out[1]
        album = "" if out[2] == "null" else out[2]
        duration = float(out[3]) if out[3] not in ("", "null") else 0.0
        pos = float(out[4]) if out[4] not in ("", "null") else 0.0
        rate = float(out[5]) if out[5] not in ("", "null") else 0.0
        return {
            "title": title,
            "artist": artist,
            "album": album,
            "sourceApp": "macOS Media",
            "durationSec": duration,
            "positionSec": pos,
            "isPlaying": rate > 0.0,
            "playbackRate": rate if rate > 0.0 else 1.0,
            "positionUpdatedUnixMs": int(time.time() * 1000),
        }
    except Exception:
        return None


def query_applescript_app(app_name):
    script = (
        f'if application "{app_name}" is running then\n'
        f'  tell application "{app_name}"\n'
        '    if player state is playing or player state is paused then\n'
        '      set tName to name of current track\n'
        '      set tArtist to artist of current track\n'
        '      set tAlbum to album of current track\n'
        '      set tDur to duration of current track\n'
        '      set tPos to player position\n'
        '      set tPlaying to (player state is playing)\n'
        '      return tName & "||" & tArtist & "||" & tAlbum & "||" & tDur & "||" & tPos & "||" & tPlaying\n'
        '    end if\n'
        '  end tell\n'
        'end if'
    )
    try:
        out = subprocess.check_output(["osascript", "-e", script], stderr=subprocess.DEVNULL, text=True, timeout=1.0).strip()
        if not out:
            return None
        parts = out.split("||")
        if len(parts) < 6:
            return None
        dur = float(parts[3])
        if app_name == "Spotify" and dur > 1000:
            dur /= 1000.0
        return {
            "title": parts[0],
            "artist": parts[1],
            "album": parts[2],
            "sourceApp": app_name,
            "durationSec": dur,
            "positionSec": float(parts[4]),
            "isPlaying": parts[5].lower() == "true",
            "playbackRate": 1.0,
            "positionUpdatedUnixMs": int(time.time() * 1000),
        }
    except Exception:
        return None


def get_now_playing():
    return (
        query_nowplaying_cli()
        or query_applescript_app("Spotify")
        or query_applescript_app("Music")
    )


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        data = get_now_playing() or {
            "title": "",
            "artist": "",
            "album": "",
            "sourceApp": "",
            "durationSec": 0.0,
            "positionSec": 0.0,
            "isPlaying": False,
            "playbackRate": 1.0,
            "positionUpdatedUnixMs": int(time.time() * 1000),
        }
        body = json.dumps(data).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, format, *args):
        pass


if __name__ == "__main__":
    print(f"Floating Lyrics macOS Bridge listening on http://127.0.0.1:{PORT}/now-playing")
    HTTPServer(("127.0.0.1", PORT), Handler).serve_forever()

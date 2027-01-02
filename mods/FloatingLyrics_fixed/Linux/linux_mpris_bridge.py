#!/usr/bin/env python3
"""
Linux MPRIS2 Media Bridge for Floating Lyrics (tModLoader).
Works with Spotify, Firefox/Chrome (YouTube, SoundCloud), VLC, Rhythmbox, Audacious, MPV (with mpris), etc.
Requires: playerctl (sudo apt install playerctl / sudo pacman -S playerctl)
"""

import json
import subprocess
import time
from http.server import BaseHTTPRequestHandler, HTTPServer

PORT = 41234


def query_playerctl():
    fmt = "{{title}}\t{{artist}}\t{{album}}\t{{playerName}}\t{{mpris:length}}\t{{position}}\t{{status}}"
    try:
        out = subprocess.check_output(
            ["playerctl", "metadata", "--format", fmt],
            stderr=subprocess.DEVNULL,
            text=True,
            timeout=1.0,
        ).strip()
        if not out:
            return None

        parts = out.split("\t")
        if len(parts) < 7:
            return None

        title, artist, album, player, length_us, pos_us, status = parts[:7]
        duration_sec = int(length_us) / 1_000_000.0 if length_us.isdigit() else 0.0
        position_sec = int(pos_us) / 1_000_000.0 if pos_us.isdigit() else 0.0
        return {
            "title": title,
            "artist": artist,
            "album": album,
            "sourceApp": player,
            "durationSec": duration_sec,
            "positionSec": position_sec,
            "isPlaying": status.lower() == "playing",
            "playbackRate": 1.0,
            "positionUpdatedUnixMs": int(time.time() * 1000),
        }
    except Exception:
        return None


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        data = query_playerctl() or {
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
    print(f"Floating Lyrics Linux MPRIS2 Bridge listening on http://127.0.0.1:{PORT}/now-playing")
    HTTPServer(("127.0.0.1", PORT), Handler).serve_forever()

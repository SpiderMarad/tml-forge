#!/usr/bin/env python3
"""
Cross-platform Mock Bridge for testing Floating Lyrics without any OS music player.
Serves a real song ("Never Gonna Give You Up" by Rick Astley) so LRCLIB fetches real synced lyrics!
"""

import json
import time
from http.server import BaseHTTPRequestHandler, HTTPServer

PORT = 41234
START_TIME = time.time()


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        elapsed = (time.time() - START_TIME) % 213.0
        payload = {
            "title": "Never Gonna Give You Up",
            "artist": "Rick Astley",
            "album": "Whenever You Need Somebody",
            "sourceApp": "Mock Test Player",
            "durationSec": 213.0,
            "positionSec": round(elapsed, 3),
            "isPlaying": True,
            "playbackRate": 1.0,
            "positionUpdatedUnixMs": int(time.time() * 1000),
        }
        body = json.dumps(payload).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, format, *args):
        pass


if __name__ == "__main__":
    print(f"Floating Lyrics Mock Bridge running at http://127.0.0.1:{PORT}/now-playing")
    HTTPServer(("127.0.0.1", PORT), Handler).serve_forever()

#!/usr/bin/env python3
"""Serve Unity WebGL builds with correct Content-Encoding for .gz files."""

from __future__ import annotations

import argparse
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


class UnityWebGLHandler(SimpleHTTPRequestHandler):
    extensions_map = {
        **SimpleHTTPRequestHandler.extensions_map,
        ".wasm": "application/wasm",
        ".data": "application/octet-stream",
        ".js": "application/javascript",
    }

    def end_headers(self) -> None:
        path = Path(self.translate_path(self.path))
        if path.suffix == ".gz":
            self.send_header("Content-Encoding", "gzip")
            # Browsers should treat the underlying type, not application/gzip
            if path.name.endswith(".js.gz"):
                self.send_header("Content-Type", "application/javascript")
            elif path.name.endswith(".wasm.gz"):
                self.send_header("Content-Type", "application/wasm")
            elif path.name.endswith(".data.gz"):
                self.send_header("Content-Type", "application/octet-stream")
        self.send_header("Cache-Control", "no-cache")
        super().end_headers()

    def guess_type(self, path: str) -> str:
        if path.endswith(".js.gz"):
            return "application/javascript"
        if path.endswith(".wasm.gz"):
            return "application/wasm"
        if path.endswith(".data.gz"):
            return "application/octet-stream"
        return super().guess_type(path)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8080)
    parser.add_argument(
        "--dir",
        type=Path,
        default=Path(__file__).resolve().parent / "WebGL",
    )
    args = parser.parse_args()

    root = args.dir.resolve()
    handler = partial(UnityWebGLHandler, directory=str(root))
    server = ThreadingHTTPServer(("127.0.0.1", args.port), handler)
    print(f"Serving {root} at http://127.0.0.1:{args.port}")
    server.serve_forever()


if __name__ == "__main__":
    main()

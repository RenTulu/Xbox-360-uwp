#!/usr/bin/env python3
"""Generate original Lumen package art. No third-party or console logos."""

import struct
import zlib
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "Assets"


def png(path: Path, w: int, h: int, rgba_fn):
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        for x in range(w):
            raw.extend(rgba_fn(x, y, w, h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    data = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
    path.write_bytes(data)


def ring(x, y, w, h, bg=(18, 22, 18, 255)):
    cx, cy = (w - 1) / 2.0, (h - 1) / 2.0
    dx, dy = x - cx, y - cy
    r = (dx * dx + dy * dy) ** 0.5
    outer = min(w, h) * 0.38
    inner = outer * 0.62
    glow = outer * 1.25
    if r < inner:
        t = r / max(inner, 1)
        g = int(40 + 80 * (1 - t))
        return (12, g, 28, 255)
    if r < outer:
        t = (r - inner) / max(outer - inner, 1)
        return (70, int(210 - 40 * t), 70, 255)
    if r < glow:
        t = (r - outer) / max(glow - outer, 1)
        a = int(180 * (1 - t))
        return (40, 160, 50, a)
    return bg


def splash(x, y, w, h):
    return ring(x, y, w, h, bg=(16, 16, 16, 255))


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    png(OUT / "StoreLogo.png", 50, 50, ring)
    png(OUT / "Square44x44Logo.png", 44, 44, ring)
    png(OUT / "Square150x150Logo.png", 150, 150, ring)
    png(OUT / "Wide310x150Logo.png", 310, 150, ring)
    png(OUT / "SplashScreen.png", 620, 300, splash)
    png(OUT / "LockScreenLogo.png", 24, 24, ring)
    print("wrote", OUT)


if __name__ == "__main__":
    main()

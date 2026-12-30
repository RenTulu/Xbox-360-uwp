#!/usr/bin/env python3
"""Generate original Neo360 package art. No third-party or console logos."""

import struct
import zlib
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "Assets"

# Original 5x7 marks for the wide tile and splash. Not a console wordmark.
GLYPHS = {
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "e": ["00000", "00000", "01110", "10001", "11111", "10000", "01110"],
    "o": ["00000", "00000", "01110", "10001", "10001", "10001", "01110"],
    "3": ["01110", "10001", "00001", "00110", "00001", "10001", "01110"],
    "6": ["00110", "01000", "10000", "11110", "10001", "10001", "01110"],
    "0": ["01110", "10001", "10011", "10101", "11001", "10001", "01110"],
}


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


def ring_at(x, y, cx, cy, size):
    dx, dy = x - cx, y - cy
    r = (dx * dx + dy * dy) ** 0.5
    outer = size * 0.38
    inner = outer * 0.62
    glow = outer * 1.28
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
    return None


def text_hit(x, y, origin_x, origin_y, scale, text="Neo360"):
    cursor = origin_x
    for ch in text:
        glyph = GLYPHS[ch]
        for gy, row in enumerate(glyph):
            for gx, bit in enumerate(row):
                if bit != "1":
                    continue
                px = cursor + gx * scale
                py = origin_y + gy * scale
                if px <= x < px + scale and py <= y < py + scale:
                    return True
        cursor += 6 * scale
    return False


def square(x, y, w, h):
    mark = ring_at(x, y, (w - 1) / 2.0, (h - 1) / 2.0, min(w, h))
    return mark if mark else (16, 18, 16, 255)


def wide(x, y, w, h):
    mark = ring_at(x, y, 52, h / 2.0, 96)
    if mark:
        return mark
    if text_hit(x, y, 108, 58, 5):
        return (245, 255, 245, 255)
    if text_hit(x, y, 109, 59, 5):
        return (70, 190, 80, 180)
    return (16, 18, 16, 255)


def splash(x, y, w, h):
    mark = ring_at(x, y, w / 2.0, h / 2.0 - 18, 180)
    if mark:
        return mark
    scale = 6
    text_w = 6 * scale * 6 - scale
    if text_hit(x, y, (w - text_w) / 2.0, h / 2.0 + 62, scale):
        return (245, 255, 245, 255)
    return (16, 16, 16, 255)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    png(OUT / "StoreLogo.png", 50, 50, square)
    png(OUT / "Square44x44Logo.png", 44, 44, square)
    png(OUT / "Square150x150Logo.png", 150, 150, square)
    png(OUT / "Wide310x150Logo.png", 310, 150, wide)
    png(OUT / "SplashScreen.png", 620, 300, splash)
    png(OUT / "LockScreenLogo.png", 24, 24, square)
    print("wrote", OUT)


if __name__ == "__main__":
    main()

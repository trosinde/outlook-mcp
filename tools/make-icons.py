"""Generates the application and tray icons (standard library only).

Run from the repository root:  python3 tools/make-icons.py
The .ico files are committed; a normal build never runs this script.
Motif: the envelope from the UI template's title bar (#005FB8), plus a status dot for the tray
(green = ready, yellow = approval pending, red = Outlook unreachable; spec section 6).
"""
import math
import struct
import zlib
from pathlib import Path

BLUE = (0x00, 0x5F, 0xB8, 255)
WHITE = (255, 255, 255, 255)
STATES = {
    "tray-ready": (0x10, 0x7C, 0x10, 255),
    "tray-attention": (0xE3, 0xB1, 0x00, 255),
    "tray-error": (0xC4, 0x2B, 0x1C, 255),
}
OUT = Path("src/OutlookMcp.Manager/Assets")


def rounded_rect(x0, y0, x1, y1, r):
    def inside(x, y):
        dx = max(x0 + r - x, 0, x - (x1 - r))
        dy = max(y0 + r - y, 0, y - (y1 - r))
        return x0 <= x <= x1 and y0 <= y <= y1 and dx * dx + dy * dy <= r * r
    return inside


def segment(ax, ay, bx, by, width):
    def inside(x, y):
        vx, vy = bx - ax, by - ay
        t = max(0.0, min(1.0, ((x - ax) * vx + (y - ay) * vy) / (vx * vx + vy * vy)))
        px, py = ax + t * vx - x, ay + t * vy - y
        return px * px + py * py <= (width / 2) ** 2
    return inside


def circle(cx, cy, r):
    return lambda x, y: (x - cx) ** 2 + (y - cy) ** 2 <= r * r


def layers(dot):
    result = [
        (rounded_rect(2, 4.5, 22, 19.5, 2.6), BLUE),
        (segment(5.5, 8.5, 12, 13.2, 2.1), WHITE),
        (segment(12, 13.2, 18.5, 8.5, 2.1), WHITE),
    ]
    if dot:
        result += [(circle(18.6, 18.6, 5.6), (0, 0, 0, 0)), (circle(18.6, 18.6, 4.3), dot)]
    return result


def render(size, dot, samples=4):
    pixels = []
    shapes = layers(dot)
    for py in range(size):
        row = []
        for px in range(size):
            acc = [0.0, 0.0, 0.0, 0.0]
            for sy in range(samples):
                for sx in range(samples):
                    x = (px + (sx + 0.5) / samples) * 24 / size
                    y = (py + (sy + 0.5) / samples) * 24 / size
                    color = (0, 0, 0, 0)
                    for test, c in shapes:
                        if test(x, y):
                            color = c  # later layers win; the clear ring cuts the envelope
                    a = color[3] / 255
                    acc[0] += color[0] * a
                    acc[1] += color[1] * a
                    acc[2] += color[2] * a
                    acc[3] += a
            n = samples * samples
            alpha = acc[3] / n
            if alpha == 0:
                row.append((0, 0, 0, 0))
            else:
                row.append(tuple(round(acc[i] / n / alpha) for i in range(3)) + (round(alpha * 255),))
        pixels.append(row)
    return pixels


def png(pixels):
    size = len(pixels)
    raw = b"".join(b"\x00" + bytes(v for p in row for v in p) for row in pixels)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def dib(pixels):
    size = len(pixels)
    header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    xor = b"".join(bytes((b, g, r, a)) for row in reversed(pixels) for (r, g, b, a) in row)
    mask_row = math.ceil(size / 32) * 4
    return header + xor + b"\x00" * (mask_row * size)


def ico(path, sizes, dot):
    images = [(s, png(render(s, dot)) if s >= 256 else dib(render(s, dot))) for s in sizes]
    offset = 6 + 16 * len(images)
    directory, blobs = b"", b""
    for s, data in images:
        directory += struct.pack("<BBBBHHII", s % 256, s % 256, 0, 0, 1, 32, len(data), offset + len(blobs))
        blobs += data
    path.write_bytes(struct.pack("<HHH", 0, 1, len(images)) + directory + blobs)


OUT.mkdir(parents=True, exist_ok=True)
ico(OUT / "app.ico", [16, 20, 24, 32, 48, 256], None)
for name, color in STATES.items():
    ico(OUT / f"{name}.ico", [16, 20, 24, 32, 48], color)
print("written:", sorted(p.name for p in OUT.glob("*.ico")))

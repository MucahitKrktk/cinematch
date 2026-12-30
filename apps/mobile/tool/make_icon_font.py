"""Writes assets/fonts/CineIcons.ttf: the app's own glyphs, drawn here on a 24-unit grid (the web draws the same shapes
as SVG in shared/ui/SwipeIcon.tsx). No dependencies; run `python3 tool/make_icon_font.py` after changing a shape."""

import math
import struct
from pathlib import Path

UPM = 960  # 40 font units per grid unit
K = UPM / 24


# ---- shapes (grid units, y down) -------------------------------------------------------------------------------------
def arc(cx, cy, r, a, b, n=10):
    return [(cx + r * math.cos(math.radians(a + (b - a) * i / n)), cy + r * math.sin(math.radians(a + (b - a) * i / n))) for i in range(n + 1)]


def rect(x, y, w, h, r):
    return arc(x + w - r, y + r, r, -90, 0) + arc(x + w - r, y + h - r, r, 0, 90) + arc(x + r, y + h - r, r, 90, 180) + arc(x + r, y + r, r, 180, 270)


def turn(points, deg, cx, cy):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return [(cx + (x - cx) * c - (y - cy) * s, cy + (x - cx) * s + (y - cy) * c) for x, y in points]


def stroke(points, width):
    """An open line with round caps, as one closed outline."""
    r = width / 2

    def normal(i):
        (x0, y0), (x1, y1) = points[max(i - 1, 0)], points[min(i + 1, len(points) - 1)]
        d = math.hypot(x1 - x0, y1 - y0)
        return (y1 - y0) / d, -(x1 - x0) / d

    left = [(x + normal(i)[0] * r, y + normal(i)[1] * r) for i, (x, y) in enumerate(points)]
    right = [(x - normal(i)[0] * r, y - normal(i)[1] * r) for i, (x, y) in enumerate(points)]

    def cap(i):
        nx, ny = normal(i)
        a = math.degrees(math.atan2(ny, nx))
        return arc(*points[i], r, a, a + 180, 8)[1:-1] if i else arc(*points[i], r, a + 180, a + 360, 8)[1:-1]

    return left + cap(len(points) - 1) + right[::-1] + cap(0)


def triangle(cx, cy, size, r):
    out = []
    for k in range(3):
        a = 120 * k
        px, py = cx + (size - 2 * r) * math.cos(math.radians(a)), cy + (size - 2 * r) * math.sin(math.radians(a))
        out += arc(px, py, r, a - 60, a + 60, 6)
    return out


FRONT = (13.9, 12.0, 9.6, 14.6, 2.7, 11)  # centre, size, corner radius, lean to the right
LINE = 1.75


def front(grow=0.0):
    cx, cy, w, h, r, lean = FRONT
    return turn(rect(cx - w / 2 - grow, cy - h / 2 - grow, w + 2 * grow, h + 2 * grow, r + grow), lean, cx, cy)


def back():
    """What shows of the card behind: its left side."""
    path = [(7.1, 5.0)] + arc(4.9, 7.4, 2.4, 270, 180) + arc(4.9, 16.2, 2.4, 180, 100)
    return stroke(turn(path, -8, 5, 12), LINE)


def play():
    cx, cy, *_ = FRONT
    return turn(triangle(cx - 0.15, cy, 3.1, 0.55), FRONT[5], cx, cy)


GLYPHS = {
    0xE900: ("swipe", [front(LINE / 2), front(-LINE / 2)[::-1], back(), play()]),
    0xE901: ("swipe.fill", [front(LINE / 2), play()[::-1], back()]),
}


# ---- TrueType --------------------------------------------------------------------------------------------------------
def signed_area(p):
    return sum(x0 * y1 - x1 * y0 for (x0, y0), (x1, y1) in zip(p, p[1:] + p[:1]))


def glyph(contours):
    pts = [[(round(x * K), round(UPM - y * K)) for x, y in c] for c in contours]
    xs, ys = [x for c in pts for x, _ in c], [y for c in pts for _, y in c]
    box = (min(xs), min(ys), max(xs), max(ys))
    data = struct.pack(">h4h", len(pts), *box)
    end = -1
    for c in pts:
        end += len(c)
        data += struct.pack(">H", end)
    data += struct.pack(">H", 0) + b"\x01" * (end + 1)
    for axis in (0, 1):
        last = 0
        for c in pts:
            for p in c:
                data += struct.pack(">h", p[axis] - last)
                last = p[axis]
    return data + b"\0" * (-len(data) % 4), box, end + 1, len(pts)


def build():
    entries = sorted(GLYPHS.items())
    glyphs = [(b"", (0, 0, 0, 0), 0, 0)] + [glyph(c) for _, (_, c) in entries]
    n = len(glyphs)
    glyf = b"".join(g[0] for g in glyphs)
    loca, at = [0], 0
    for g in glyphs:
        at += len(g[0])
        loca.append(at)
    seg = [(code, code, i + 1) for i, (code, _) in enumerate(entries)] + [(0xFFFF, 0xFFFF, 0)]
    count = len(seg)
    p2 = 2 ** int(math.log2(count)) * 2
    sub = struct.pack(">HHHH", count * 2, p2, int(math.log2(p2 / 2)), count * 2 - p2)
    sub += b"".join(struct.pack(">H", s[1]) for s in seg) + b"\0\0" + b"".join(struct.pack(">H", s[0]) for s in seg)
    sub += b"".join(struct.pack(">H", (g - s) % 65536 if g else 1) for s, _, g in seg) + b"\0\0" * count
    cmap = struct.pack(">HHHHI", 0, 1, 3, 1, 12) + struct.pack(">HHH", 4, len(sub) + 6, 0) + sub
    names = {1: "CineIcons", 2: "Regular", 3: "CineIcons 1", 4: "CineIcons", 5: "Version 1.0", 6: "CineIcons"}
    strings, records = b"", b""
    for key, text in names.items():
        raw = text.encode("utf-16-be")
        records += struct.pack(">6H", 3, 1, 0x409, key, len(raw), len(strings))
        strings += raw
    name = struct.pack(">HHH", 0, len(names), 6 + len(records)) + records + strings
    full = (min(g[1][0] for g in glyphs[1:]), min(g[1][1] for g in glyphs[1:]), max(g[1][2] for g in glyphs[1:]), max(g[1][3] for g in glyphs[1:]))
    os2 = struct.pack(">HhHHH10hh10s4I4sHHHhhhHH", 4, UPM, 400, 5, 0, *([0] * 10), 0, b"\0" * 10, 0, 0, 0, 0, b"CINE", 0x40, entries[0][0], entries[-1][0], UPM, 0, 0, UPM, 0)
    os2 += struct.pack(">IIhhHHH", 1, 0, UPM // 2, UPM, 0, 32, 1)
    tables = {
        b"OS/2": os2,
        b"cmap": cmap,
        b"glyf": glyf,
        b"head": struct.pack(">IIIIHHQQ4hHHhhh", 0x10000, 0x10000, 0, 0x5F0F3CF5, 0b11, UPM, 0, 0, *full, 0, 8, 2, 1, 0),
        b"hhea": struct.pack(">I3hH11hH", 0x10000, UPM, 0, 0, UPM, 0, 0, UPM, 1, 0, 0, 0, 0, 0, 0, 0, n),
        b"hmtx": b"".join(struct.pack(">Hh", UPM, g[1][0]) for g in glyphs),
        b"loca": struct.pack(f">{n + 1}I", *loca),
        b"maxp": struct.pack(">I14H", 0x10000, n, max(g[2] for g in glyphs), max(g[3] for g in glyphs), 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0),
        b"name": name,
        b"post": struct.pack(">IIhhIIIII", 0x30000, 0, 0, 0, 1, 0, 0, 0, 0),
    }

    def checksum(b):
        b += b"\0" * (-len(b) % 4)
        return sum(struct.unpack(f">{len(b) // 4}I", b)) % 2**32

    k = len(tables)
    s = 2 ** int(math.log2(k)) * 16
    head = struct.pack(">IHHHH", 0x10000, k, s, int(math.log2(s / 16)), k * 16 - s)
    offset, directory, body, head_at = 12 + 16 * k, b"", b"", 0
    for tag, raw in sorted(tables.items()):
        if tag == b"head":
            head_at = offset
        directory += tag + struct.pack(">III", checksum(raw), offset, len(raw))
        padded = raw + b"\0" * (-len(raw) % 4)
        body += padded
        offset += len(padded)
    font = bytearray(head + directory + body)
    struct.pack_into(">I", font, head_at + 8, (0xB1B0AFBA - checksum(bytes(font))) % 2**32)
    return bytes(font)


if __name__ == "__main__":
    # Outlines run clockwise and holes the other way; the shapes above are written that way round.
    for _, (label, contours) in GLYPHS.items():
        assert signed_area(contours[0]) > 0, label
    out = Path(__file__).parent.parent / "assets/fonts/CineIcons.ttf"
    out.write_bytes(build())
    print(out, len(build()))

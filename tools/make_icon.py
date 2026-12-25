"""Generate the embedded 32x32 application icon (ICO, 32bpp BGRA) with stdlib only."""
import os
import struct

SIZE = 32


def rounded_rect(x, y, radius=6):
    if x < radius and y < radius:
        return (x - radius) ** 2 + (y - radius) ** 2 <= radius ** 2
    if x >= SIZE - radius and y < radius:
        return (x - (SIZE - radius - 1)) ** 2 + (y - radius) ** 2 <= radius ** 2
    if x < radius and y >= SIZE - radius:
        return (x - radius) ** 2 + (y - (SIZE - radius - 1)) ** 2 <= radius ** 2
    if x >= SIZE - radius and y >= SIZE - radius:
        return (x - (SIZE - radius - 1)) ** 2 + (y - (SIZE - radius - 1)) ** 2 <= radius ** 2
    return True


def in_triangle(px, py, a, b, c):
    def sign(p1, p2, p3):
        return (p1[0] - p3[0]) * (p2[1] - p3[1]) - (p2[0] - p3[0]) * (p1[1] - p3[1])
    d1 = sign((px, py), a, b)
    d2 = sign((px, py), b, c)
    d3 = sign((px, py), c, a)
    has_neg = (d1 < 0) or (d2 < 0) or (d3 < 0)
    has_pos = (d1 > 0) or (d2 > 0) or (d3 > 0)
    return not (has_neg and has_pos)


def build_pixels():
    rows = []
    for y in range(SIZE):
        row = bytearray()
        for x in range(SIZE):
            if not rounded_rect(x, y):
                row.extend((0, 0, 0, 0))
                continue
            t = y / (SIZE - 1)
            r = int(37 * (1 - t) + 29 * t)
            g = int(99 * (1 - t) + 78 * t)
            b = int(235 * (1 - t) + 216 * t)
            # White play triangle
            if in_triangle(x + 0.5, y + 0.5, (12.0, 9.0), (12.0, 23.0), (24.0, 16.0)):
                r, g, b = 255, 255, 255
            row.extend((b, g, r, 255))  # BGRA
        rows.append(bytes(row))
    return b"".join(reversed(rows))  # BMP rows are bottom-up


def main():
    pixels = build_pixels()
    mask = b"\x00" * (SIZE * 4)  # 32 bits per row, padded to 4 bytes
    header = struct.pack("<IiiHHIIiiII", 40, SIZE, SIZE * 2, 1, 32, 0,
                         len(pixels) + len(mask), 0, 0, 0, 0)
    image = header + pixels + mask
    icondir = struct.pack("<HHH", 0, 1, 1)
    entry = struct.pack("<BBBBHHII", SIZE, SIZE, 0, 0, 1, 32, len(image), 22)
    out = os.path.join(os.path.dirname(__file__), "..", "src", "LiteWallpaper", "Assets", "app.ico")
    with open(out, "wb") as f:
        f.write(icondir + entry + image)
    print("Wrote", os.path.abspath(out), len(icondir + entry + image), "bytes")


if __name__ == "__main__":
    main()

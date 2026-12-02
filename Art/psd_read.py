"""Minimal Photoshop (.psd) reader: every layer (raw, RLE or ZIP channels, 8-bit RGB) composited into one RGBA image.
Pillow only reads the saved preview, and skips ZIP-compressed layers; this reads the layers themselves.

  python -I psd_read.py <file.psd> <out.png>
Hidden layers are skipped; opacity is applied; blend modes are all treated as normal.
"""
import struct
import sys
import zlib

from PIL import Image


def _rle(data, pos, w, h):
    counts = struct.unpack_from(f">{h}H", data, pos)
    pos += 2 * h
    out = bytearray()
    for c in counts:
        row, end = bytearray(), pos + c
        while pos < end:
            n = data[pos]
            pos += 1
            if n < 128:
                row += data[pos:pos + n + 1]
                pos += n + 1
            elif n > 128:
                row += bytes([data[pos]]) * (257 - n)
                pos += 1
        out += row[:w].ljust(w, b"\0")
    return bytes(out)


def _channel(data, pos, length, w, h):
    comp = struct.unpack_from(">H", data, pos)[0]
    body = data[pos + 2:pos + length]
    if w * h == 0:
        return b""
    if comp == 0:
        return bytes(body[:w * h])
    if comp == 1:
        return _rle(data, pos + 2, w, h)
    raw = bytearray(zlib.decompress(body))
    if comp == 3:  # ZIP with prediction: each byte stored as the difference from the one before it in the row
        for y in range(h):
            for x in range(1, w):
                i = y * w + x
                raw[i] = (raw[i] + raw[i - 1]) & 0xFF
    return bytes(raw[:w * h])


def read(path):
    data = open(path, "rb").read()
    sig, ver, _, channels, H, W, depth, mode = struct.unpack_from(">4sH6sHIIHH", data, 0)
    assert sig == b"8BPS" and ver == 1 and depth == 8 and mode == 3, "only 8-bit RGB .psd"
    pos = 26
    pos += 4 + struct.unpack_from(">I", data, pos)[0]  # colour mode data
    pos += 4 + struct.unpack_from(">I", data, pos)[0]  # image resources
    pos += 4  # layer and mask info length
    pos += 4  # layer info length
    count = abs(struct.unpack_from(">h", data, pos)[0])
    pos += 2
    layers = []
    for _ in range(count):
        top, left, bottom, right, nch = struct.unpack_from(">iiiiH", data, pos)
        pos += 18
        chans = []
        for _ in range(nch):
            cid, ln = struct.unpack_from(">hI", data, pos)
            chans.append((cid, ln))
            pos += 6
        _, _, opacity, _, flags, _ = struct.unpack_from(">4s4sBBBB", data, pos)
        pos += 12
        extra = struct.unpack_from(">I", data, pos)[0]
        e = pos + 4
        mask_len = struct.unpack_from(">I", data, e)[0]
        e += 4 + mask_len
        e += 4 + struct.unpack_from(">I", data, e)[0]  # blending ranges
        name_len = data[e]
        name = data[e + 1:e + 1 + name_len].decode("latin-1")
        pos += 4 + extra
        layers.append({"name": name, "rect": (left, top, right, bottom), "chans": chans, "opacity": opacity,
                       "visible": not (flags & 2)})
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for L in layers:
        left, top, right, bottom = L["rect"]
        w, h = right - left, bottom - top
        planes = {}
        for cid, ln in L["chans"]:
            planes[cid] = _channel(data, pos, ln, w, h)
            pos += ln
        if not L["visible"] or w <= 0 or h <= 0:
            continue
        band = lambda cid: Image.frombytes("L", (w, h), planes[cid]) if cid in planes else None
        a = band(-1) or Image.new("L", (w, h), 255)
        if L["opacity"] < 255:
            a = a.point(lambda v: v * L["opacity"] // 255)
        img = Image.merge("RGBA", (band(0), band(1), band(2), a))
        layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        layer.paste(img, (left, top))
        out.alpha_composite(layer)
    return out, [L["name"] for L in layers]


if __name__ == "__main__":
    img, names = read(sys.argv[1])
    print("layers:", names)
    img.save(sys.argv[2])

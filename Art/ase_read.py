"""Minimal Aseprite (.ase) reader: layers, frames (with durations), tags, cels -> PIL images.
Usage: python -I ase_read.py <file.ase> <out dir>   (writes <name>_<layer>_<frame>.png and <name>_f<frame>.png)"""
import os
import struct
import sys
import zlib
from PIL import Image


def read(path):
    data = open(path, "rb").read()
    size, magic, nframes, w, h, depth = struct.unpack_from("<IHHHHH", data, 0)
    assert magic == 0xA5E0, "not an .ase file"
    transparent_index = data[28]
    pos = 128
    layers, frames, tags, palette = [], [], [], {}
    for fi in range(nframes):
        fsize, fmagic, old_chunks, duration = struct.unpack_from("<IHHH", data, pos)
        new_chunks = struct.unpack_from("<I", data, pos + 12)[0]
        n = new_chunks or old_chunks
        cpos = pos + 16
        cels = []
        for _ in range(n):
            csize, ctype = struct.unpack_from("<IH", data, cpos)
            body = cpos + 6
            if ctype == 0x2004:  # layer
                flags, ltype, child, _, _, blend, opacity = struct.unpack_from("<HHHHHHB", data, body)
                nlen = struct.unpack_from("<H", data, body + 16)[0]
                name = data[body + 18: body + 18 + nlen].decode("utf-8", "replace")
                layers.append({"name": name, "visible": bool(flags & 1), "type": ltype, "opacity": opacity})
            elif ctype == 0x2005:  # cel
                li, x, y, op, ctyp = struct.unpack_from("<HhhBH", data, body)
                p = body + 16
                if ctyp in (0, 2):
                    cw, ch = struct.unpack_from("<HH", data, p)
                    raw = data[p + 4: cpos + csize]
                    if ctyp == 2:
                        raw = zlib.decompress(raw)
                    cels.append({"layer": li, "x": x, "y": y, "w": cw, "h": ch, "raw": raw, "opacity": op})
                elif ctyp == 1:
                    link = struct.unpack_from("<H", data, p)[0]
                    cels.append({"layer": li, "link": link, "x": x, "y": y})
            elif ctype == 0x2019:  # palette
                psize, first, last = struct.unpack_from("<III", data, body)
                p = body + 20
                for i in range(first, last + 1):
                    flags, r, g, b, a = struct.unpack_from("<HBBBB", data, p)
                    p += 6
                    if flags & 1:
                        nl = struct.unpack_from("<H", data, p)[0]
                        p += 2 + nl
                    palette[i] = (r, g, b, a)
            elif ctype == 0x0004 and not palette:  # old palette
                npk = struct.unpack_from("<H", data, body)[0]
                p, idx = body + 2, 0
                for _ in range(npk):
                    skip, cnt = data[p], data[p + 1] or 256
                    p += 2
                    idx += skip
                    for _ in range(cnt):
                        palette[idx] = (data[p], data[p + 1], data[p + 2], 255)
                        p += 3
                        idx += 1
            elif ctype == 0x2018:  # tags
                ntags = struct.unpack_from("<H", data, body)[0]
                p = body + 10
                for _ in range(ntags):
                    fr, to, direction = struct.unpack_from("<HHB", data, p)
                    nl = struct.unpack_from("<H", data, p + 17)[0]
                    tags.append({"from": fr, "to": to, "name": data[p + 19: p + 19 + nl].decode()})
                    p += 19 + nl
            cpos += csize
        frames.append({"duration": duration, "cels": cels})
        pos += fsize

    def cel_image(c):
        img = Image.new("RGBA", (c["w"], c["h"]))
        px = img.load()
        raw = c["raw"]
        bpp = depth // 8
        for yy in range(c["h"]):
            for xx in range(c["w"]):
                o = (yy * c["w"] + xx) * bpp
                if depth == 32:
                    px[xx, yy] = tuple(raw[o:o + 4])
                elif depth == 16:
                    v, a = raw[o], raw[o + 1]
                    px[xx, yy] = (v, v, v, a)
                else:
                    i = raw[o]
                    px[xx, yy] = (0, 0, 0, 0) if i == transparent_index else palette.get(i, (0, 0, 0, 255))
        return img

    # resolve linked cels and build images
    for fi, f in enumerate(frames):
        for c in f["cels"]:
            if "link" in c:
                src = next(s for s in frames[c["link"]]["cels"] if s["layer"] == c["layer"])
                c.update({k: src[k] for k in ("x", "y", "w", "h", "raw", "opacity")})
            c["image"] = cel_image(c)
    return {"w": w, "h": h, "depth": depth, "layers": layers, "frames": frames, "tags": tags}


def layer_frame(doc, li, fi):
    img = Image.new("RGBA", (doc["w"], doc["h"]))
    for c in doc["frames"][fi]["cels"]:
        if c["layer"] == li:
            img.alpha_composite(c["image"], (max(c["x"], 0), max(c["y"], 0)) if c["x"] >= 0 and c["y"] >= 0 else (0, 0))
    return img


def flat(doc, fi):
    img = Image.new("RGBA", (doc["w"], doc["h"]))
    for li, layer in enumerate(doc["layers"]):
        if layer["visible"] and layer["type"] == 0:
            img.alpha_composite(layer_frame(doc, li, fi))
    return img


if __name__ == "__main__":
    doc = read(sys.argv[1])
    out = sys.argv[2]
    name = os.path.splitext(os.path.basename(sys.argv[1]))[0]
    print(f"{name}: {doc['w']}x{doc['h']} depth {doc['depth']}, {len(doc['frames'])} frames "
          f"{[f['duration'] for f in doc['frames']]} ms, tags {doc['tags']}")
    for li, l in enumerate(doc["layers"]):
        print(f"  layer {li}: {l['name']!r} visible={l['visible']} type={l['type']}")
        for fi in range(len(doc["frames"])):
            im = layer_frame(doc, li, fi)
            bbox = im.getbbox()
            if bbox:
                im.save(os.path.join(out, f"{name}_{l['name']}_{fi}.png"))
                print(f"     frame {fi}: content bbox {bbox}")
    for fi in range(len(doc["frames"])):
        flat(doc, fi).save(os.path.join(out, f"{name}_f{fi}.png"))

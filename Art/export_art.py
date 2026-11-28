"""Exports the Aseprite art in Art/*.ase to the PNGs the game uses. Re-run after editing the .ase files:
    python -I Art/export_art.py
then rebuild the APK (Pixel Climb > Build Level Test APK).
Knight pieces keep the full 32x32 canvas so they line up with one shared pivot."""
import os
import sys
from collections import deque
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
sys.path.insert(0, HERE)
import ase_read as A  # noqa: E402

P = os.path.join(ROOT, "Assets", "Textures", "Player")
E = os.path.join(ROOT, "Assets", "Textures", "Enemies")


def layer(doc, name, frame=0):
    i = next(i for i, l in enumerate(doc["layers"]) if l["name"] == name)
    return A.layer_frame(doc, i, frame)


def opaque_count(img):
    return sum(1 for y in range(img.height) for x in range(img.width) if img.getpixel((x, y))[3])


def components(img):
    """Splits an image into its separate (8-connected) pixel islands."""
    px, w, h = img.load(), img.width, img.height
    seen, out = set(), []
    for y in range(h):
        for x in range(w):
            if px[x, y][3] and (x, y) not in seen:
                part = Image.new("RGBA", (w, h))
                q = deque([(x, y)])
                seen.add((x, y))
                while q:
                    cx, cy = q.popleft()
                    part.putpixel((cx, cy), px[cx, cy])
                    for dx in (-1, 0, 1):
                        for dy in (-1, 0, 1):
                            nx, ny = cx + dx, cy + dy
                            if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3] and (nx, ny) not in seen:
                                seen.add((nx, ny))
                                q.append((nx, ny))
                out.append(part)
    return out


# Idle animation: the visible layers of each frame (knight + outline).
anim = A.read(os.path.join(HERE, "Hero_anim.ase"))
for f in range(len(anim["frames"])):
    A.flat(anim, f).save(os.path.join(P, f"Knight_Idle_{f}.png"))

# Sword and shield where Hero.ase places them on the knight.
hero = A.read(os.path.join(HERE, "Hero.ase"))
sword = layer(hero, "Layer 3")
sword.save(os.path.join(P, "Knight_Sword.png"))
layer(hero, "Layer 2").save(os.path.join(P, "Knight_Shield.png"))
sword.crop(sword.getbbox()).save(os.path.join(P, "Sword.png"))  # the thrown sword, centred

# The little hand: the smallest island on Hero_Adds' sword layer.
adds = A.read(os.path.join(HERE, "Hero_Adds.ase"))
min(components(layer(adds, "Layer 3")), key=opaque_count).save(os.path.join(P, "Knight_Hand.png"))

# Enemy health pills: empty (dark), full (red), gold, stacked in Enemy_health.ase.
health = A.flat(A.read(os.path.join(HERE, "Enemy_health.ase")), 0)
health.crop((2, 1, 13, 5)).save(os.path.join(E, "HP_Pill_Empty.png"))
health.crop((2, 6, 13, 10)).save(os.path.join(E, "HP_Pill_Full.png"))
health.crop((2, 11, 13, 15)).save(os.path.join(E, "HP_Pill_Gold.png"))
print("exported")

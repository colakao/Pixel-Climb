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


# Hero_anim.ase frames (1-based in Aseprite): 1-2 idle, 3 (copy of idle 1, not exported), 4-7 walk,
# 8 plunge wind-up, 9 plunge bash, 10-12 recovery, 13-16 air roll, 17 hanging on a vine (wall on his left).
anim = A.read(os.path.join(HERE, "Hero_anim.ase"))
HERO_FRAMES = ["Knight_Idle_0", "Knight_Idle_1", None,
               "Knight_Walk_0", "Knight_Walk_1", "Knight_Walk_2", "Knight_Walk_3",
               "Knight_Windup", "Knight_Bash",
               "Knight_Recover_0", "Knight_Recover_1", "Knight_Recover_2",
               "Knight_Roll_0", "Knight_Roll_1", "Knight_Roll_2", "Knight_Roll_3",
               "Knight_Cling"]
for f, name in enumerate(HERO_FRAMES[:len(anim["frames"])]):
    if name:
        A.flat(anim, f).save(os.path.join(P, name + ".png"))

# Sword and shield where Hero.ase places them on the knight. Hero_Adds.ase has the same pieces as a parts sheet
# with the current outline colour: Hero.ase's white outlines are swapped for it.
adds = A.read(os.path.join(HERE, "Hero_Adds.ase"))
adds_sword = layer(adds, "Layer 3")
OUTLINE = min({p for p in adds_sword.getdata() if p[3]}, key=lambda p: sum(p[:3]))  # darkest colour = outline


def outlined(img):
    px = img.load()
    for y in range(img.height):
        for x in range(img.width):
            if px[x, y] == (255, 255, 255, 255):
                px[x, y] = OUTLINE
    return img


hero = A.read(os.path.join(HERE, "Hero.ase"))
sword = outlined(layer(hero, "Layer 3"))
sword.save(os.path.join(P, "Knight_Sword.png"))
outlined(layer(hero, "Layer 2")).save(os.path.join(P, "Knight_Shield.png"))
thrown = sword.crop(sword.getbbox())
thrown.save(os.path.join(P, "Sword.png"))  # the thrown sword, centred
# Plunge: the same sword turned blade-down (hilt on top) and blade-up (raised in the wind-up). Turned 135 degrees with
# nearest-pixel sampling, so a few pixels shift: a hand-drawn Knight_SwordDown.png can replace it (then skip this).
down = thrown.rotate(135, Image.NEAREST, expand=True)
down = down.crop(down.getbbox())
down.save(os.path.join(P, "Knight_SwordDown.png"))
down.rotate(180).save(os.path.join(P, "Knight_SwordUp.png"))

# The little hand: the smallest island on Hero_Adds' sword layer.
min(components(layer(adds, "Layer 3")), key=opaque_count).save(os.path.join(P, "Knight_Hand.png"))

# The condor that carries the knight off at the stage exit (Tileset Guide/Bird.ase), cropped to the bird.
# Same pixel size as everything else (8 px per cell), so it's huge next to the knight.
condor = A.flat(A.read(os.path.join(HERE, "Tileset Guide", "Bird.ase")), 0)
condor.crop(condor.getbbox()).save(os.path.join(ROOT, "Assets", "Textures", "Tilesets", "Condor.png"))

# Enemy health pills: empty (dark), full (red), gold, stacked in Enemy_health.ase.
health = A.flat(A.read(os.path.join(HERE, "Enemy_health.ase")), 0)
health.crop((2, 1, 13, 5)).save(os.path.join(E, "HP_Pill_Empty.png"))
health.crop((2, 6, 13, 10)).save(os.path.join(E, "HP_Pill_Full.png"))
health.crop((2, 11, 13, 15)).save(os.path.join(E, "HP_Pill_Gold.png"))
print("exported")

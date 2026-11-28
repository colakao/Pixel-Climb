"""Uploads every level (Assets/Resources/Levels) and layer set (Assets/Resources/Layers) to
https://pixelclimb-levels.web.app. In the Pixel Climb Levels app, tap Reload to get them.
Each level and layer is first played by check_level.py; anything that can't be finished stops the upload.
Results are cached in .check_cache.json, so only changed levels/layers are checked again.
Run from anywhere: python -I LevelServer/upload_levels.py
"""
import glob
import hashlib
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import check_level  # noqa: E402

ROOT = os.path.join(HERE, "..", "Assets", "Resources")
OUT = os.path.join(HERE, "public")
CACHE_PATH = os.path.join(HERE, ".check_cache.json")
cache = json.load(open(CACHE_PATH)) if os.path.exists(CACHE_PATH) else {}


def jump_rows(rows):
    """Rows as the jump check sees them: enemies (M) and flags (F) don't change where you can jump."""
    return [r.replace("M", ".").replace("F", ".") for r in rows]


def cached_check(key_data, run):
    """Runs a check unless this exact content already passed."""
    key = hashlib.sha1(json.dumps(key_data, sort_keys=True).encode()).hexdigest()
    if cache.get(key):
        print("unchanged, passed before")
        return True
    ok = run()
    if ok:
        cache[key] = True
        json.dump(cache, open(CACHE_PATH, "w"))
    return ok


shutil.rmtree(OUT, ignore_errors=True)
os.makedirs(os.path.join(OUT, "levels"))
os.makedirs(os.path.join(OUT, "layers"))
os.makedirs(os.path.join(OUT, "cells"))
levels, stages, cell_sets = [], [], []

for path in sorted(glob.glob(os.path.join(ROOT, "Levels", "*.json"))):
    name = os.path.splitext(os.path.basename(path))[0]
    try:
        data = json.load(open(path, encoding="utf-8"))
        assert data.get("rows"), "no rows"
    except Exception as e:  # catch typos before they reach the phone
        sys.exit(f"{name}.json is broken: {e}")
    print(f"Level {name}: ", end="", flush=True)
    gaps = check_level.gap_problems(data["rows"])
    if gaps:
        sys.exit(f"vertical gap smaller than {check_level.MIN_GAP} at (x, row from bottom): {gaps}")
    level_key = {"v": 2, "rows": jump_rows(data["rows"]), **{k: data.get(k) for k in ("jumpForce", "gravity", "wallBounce")}}
    if not cached_check(level_key, lambda: check_level.check(data, quiet=True)):
        sys.exit(f"{name} can't be finished, not uploading. Details: python -I LevelServer/check_level.py {path}")
    shutil.copy(path, os.path.join(OUT, "levels", name + ".json"))
    levels.append(name)

for path in sorted(glob.glob(os.path.join(ROOT, "Layers", "*.json"))):
    name = os.path.splitext(os.path.basename(path))[0]
    try:
        layer_set = json.load(open(path, encoding="utf-8"))
        assert layer_set.get("layers"), "no layers"
    except Exception as e:
        sys.exit(f"Layers {name}.json is broken: {e}")
    physics = {k: layer_set.get(k) for k in ("jumpForce", "gravity", "wallBounce")}
    for layer in layer_set["layers"]:
        print(f"Layer {name} / {layer['name']}: ", end="", flush=True)
        if len(layer["rows"]) < 6 or len({len(r) for r in layer["rows"]}) != 1:
            sys.exit("must be at least 6 rows of equal width")
        gaps = check_level.gap_problems(layer["rows"])
        if gaps:
            sys.exit(f"vertical gap smaller than {check_level.MIN_GAP} at (x, row from bottom): {gaps}")
        try:
            test = check_level.layer_test_level(layer_set, layer)
        except ValueError as e:
            sys.exit(str(e))
        if not cached_check({"v": 2, "layer": jump_rows(layer["rows"]), **physics}, lambda: check_level.check(test, quiet=True)):
            sys.exit(f"Layer '{layer['name']}' can't be crossed, not uploading. "
                     f"Details: python -I LevelServer/check_level.py {path}")
    shutil.copy(path, os.path.join(OUT, "layers", name + ".json"))
    stages.append(name)

# Cell sets (cell-grid levels). Pieces are checked by LevelServer/cells.py when they're written.
for path in sorted(glob.glob(os.path.join(ROOT, "Cells", "*.json"))):
    name = os.path.splitext(os.path.basename(path))[0]
    try:
        cs = json.load(open(path, encoding="utf-8"))
        assert cs.get("cells"), "no cells"
        assert all(len(c["rows"]) == 20 and all(len(r) == 20 for r in c["rows"]) for c in cs["cells"]), "cells must be 20x20"
    except Exception as e:
        sys.exit(f"Cells {name}.json is broken: {e}")
    shutil.copy(path, os.path.join(OUT, "cells", name + ".json"))
    cell_sets.append(name)

json.dump({"levels": levels, "stages": stages, "cells": cell_sets}, open(os.path.join(OUT, "levels", "index.json"), "w"))
print("Levels:", ", ".join(levels), "| Layer sets:", ", ".join(stages), "| Cell sets:", ", ".join(cell_sets))

firebase = "firebase.cmd" if os.name == "nt" else "firebase"
result = subprocess.run([firebase, "deploy", "--only", "hosting", "--non-interactive"], cwd=HERE)
if result.returncode:
    sys.exit("Upload failed (is the Firebase CLI logged in? run: firebase login)")
print("Uploaded. Tap Reload in Pixel Climb Levels.")

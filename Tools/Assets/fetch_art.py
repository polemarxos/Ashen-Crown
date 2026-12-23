#!/usr/bin/env python3
"""Downloads the CC0 art used by Ashen Crown into Assets/AshenCrown/Resources/Art.
Poly Haven textures (1k jpg: diff, nor_gl, rough) and models (1k fbx + textures).
Run from the repo root: python3 Tools/Assets/fetch_art.py [names...]"""
import json, os, sys, time, urllib.request

ROOT = os.path.join("Assets", "AshenCrown", "Resources", "Art")
TEXTURES = ["castle_brick_07", "medieval_wall_01", "stone_tiles_02", "mixed_stone_tiles",
            "dark_wooden_planks", "rusty_metal_02", "metal_plate", "brown_leather", "castle_wall_slates", "rough_linen", "velour_velvet", "fabric_leather_02",
            # world areas
            "cobblestone_floor_08", "grassy_cobblestone", "brown_mud_leaves_01", "forest_ground_04", "forest_leaves_02",
            "leaves_forest_ground", "mossy_rock", "mud_forest", "muddy_tracks", "brown_mud_02", "rock_pitted_mossy",
            "snow_02", "snow_floor", "rock_wall_08", "old_stone_wall", "stone_pathway", "rock_wall_02", "rock_wall_15",
            "cracked_red_ground", "burned_ground_01",
            # camp + world look round (23 Dec 2026)
            "forest_floor", "forest_ground_05", "leafy_grass", "mossy_cobblestone", "moss_wood", "sparse_grass",
            "bark_brown_02", "rust_coarse_01", "rusty_metal_grid", "wood_planks_dirt", "brown_mud_rocks_01"]
MODELS = ["kite_shield", "ornate_medieval_mace", "ornate_medieval_dagger", "wooden_axe", "large_castle_door",
          "large_iron_gate", "treasure_chest", "wine_barrel_01", "wooden_crate_01", "Chandelier_01",
          "wooden_candlestick", "gothic_statue", "stone_fire_pit", "Lantern_01",
          "wooden_bookshelf_worn",
          # world areas
          "dead_tree_trunk", "dead_tree_trunk_02", "tree_stump_01", "root_cluster_01", "fern_02", "shrub_01", "shrub_02",
          "grass_bermuda_01", "grass_medium_01", "rock_moss_set_01", "rock_moss_set_02", "boulder_01", "namaqualand_boulder_02",
          "rock_07", "moss_01", "weed_plant_02", "nettle_plant",
          # rock and urn upgrade
          "rock_09", "rock_face_01", "rock_face_02", "namaqualand_boulder_03", "namaqualand_boulder_04", "stone_01",
          "ceramic_vase_02", "ceramic_vase_03", "antique_ceramic_vase_01", "planter_pot_clay",
          # camp + world look round (23 Dec 2026)
          "wooden_table_02", "wooden_stool_01", "folding_wooden_stool",
          "wooden_bucket_01", "wicker_basket_01", "wooden_crate_02",
          "book_encyclopedia_set_01", "wooden_lantern_01", "wooden_axe_02", "ornate_war_hammer",
          "tree_stump_02", "dry_branches_medium_01", "brass_candleholders", 
          "shrub_03", "shrub_04", "root_cluster_02"]
HDRIS = ["belfast_sunset_puresky", "misty_pines", "moonless_golf", "horn-koppe_snow"]
UA = {"User-Agent": "AshenCrown-fetch/1.0"}

def get(url, tries=4):
    for i in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
                return r.read()
        except Exception as e:
            print("  retry", url, e); time.sleep(2 + 3 * i)
    raise SystemExit("failed: " + url)

def save(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f: f.write(data)

def save_exr_as_png(path, data):
    """Poly Haven ships some maps as EXR. Convert to 8-bit PNG (pip install OpenEXR opencv-python-headless)."""
    import tempfile, OpenEXR, numpy as np, cv2
    with tempfile.NamedTemporaryFile(suffix=".exr", delete=False) as t:
        t.write(data); tmp = t.name
    ch = OpenEXR.File(tmp).channels()
    os.unlink(tmp)
    def get_c(*names):
        for n in names:
            for k, v in ch.items():
                if k == n or k.endswith("." + n): return np.asarray(v.pixels, dtype=np.float32)
        return None
    if "RGB" in ch or "RGBA" in ch:
        px = np.asarray((ch.get("RGB") or ch.get("RGBA")).pixels, dtype=np.float32)[..., :3]
        img = px
    else:
        r, g, b, y = get_c("R"), get_c("G"), get_c("B"), get_c("Y")
        img = np.dstack([r, g, b]) if r is not None else y
    img = np.clip(img, 0, 1)
    if img.ndim == 3: img = img[:, :, ::-1]  # RGB -> BGR for cv2
    os.makedirs(os.path.dirname(path), exist_ok=True)
    cv2.imwrite(path, (img * 255 + 0.5).astype(np.uint8))

def texture(name):
    files = json.loads(get("https://api.polyhaven.com/files/" + name))
    for key, short in (("Diffuse", "diff"), ("nor_gl", "nor"), ("Rough", "rough")):
        if key not in files: continue
        url = files[key]["1k"]["jpg"]["url"]
        save(os.path.join(ROOT, "Textures", name, f"{name}_{short}.jpg"), get(url))
    print("texture", name)

def model(name):
    files = json.loads(get("https://api.polyhaven.com/files/" + name))
    fbx = files["fbx"]["1k"]["fbx"]
    folder = os.path.join(ROOT, "Models", name)
    save(os.path.join(folder, os.path.basename(fbx["url"])), get(fbx["url"]))
    for rel, info in fbx.get("include", {}).items():
        if "_dx_" in rel or "_arm_" in rel or "_ao_" in rel or "paint_mask" in rel: continue  # Unity: GL normals; AO/ARM unused
        data = get(info["url"])
        if rel.endswith(".exr"):  # ArtSetup reads png/jpg only: convert
            save_exr_as_png(os.path.join(folder, rel[:-4] + ".png"), data)
            continue
        save(os.path.join(folder, rel), data)
    print("model", name)

def hdri(name):
    files = json.loads(get("https://api.polyhaven.com/files/" + name))
    save(os.path.join(ROOT, "Sky", name + ".hdr"), get(files["hdri"]["1k"]["hdr"]["url"]))
    print("hdri", name)

if __name__ == "__main__":
    want = set(sys.argv[1:])
    for h in HDRIS:
        if not want or h in want: hdri(h)
    for t in TEXTURES:
        if not want or t in want: texture(t)
    for m in MODELS:
        if not want or m in want: model(m)

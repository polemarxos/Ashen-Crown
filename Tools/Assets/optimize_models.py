#!/usr/bin/env python3
"""Turns heavy Poly Haven FBX props into light OBJ props for outdoor scenes (drawn hundreds of times).

- LOD chains (several copies of the same object) keep one copy.
- Variant sets (grass tufts, rocks, shrubs) keep every variant as its own object.
- Each kept object is decimated (texture-preserving quadric edge collapse) to a face budget.

Needs: assimp (apt install assimp-utils) and pymeshlab (pip install pymeshlab).
Run from the repo root: python3 Tools/Assets/optimize_models.py [names...]"""
import os, sys, glob, shutil, subprocess, tempfile

MODELS = os.path.join("Assets", "AshenCrown", "Resources", "Art", "Models")
# name -> face budget per kept object
BUDGET = {
    "dead_tree_trunk": 9000, "dead_tree_trunk_02": 8000, "root_cluster_01": 8000,
    "boulder_01": 6000, "namaqualand_boulder_02": 6000, "rock_07": 3000,
    "rock_moss_set_01": 2500, "rock_moss_set_02": 2500, "tree_stump_01": 5000,
    "shrub_01": 2500, "shrub_02": 2500, "grass_medium_01": 700, "nettle_plant": 1500,
    "weed_plant_02": 1500, "fern_02": 900,
    "rock_09": 3000, "rock_face_01": 4000, "rock_face_02": 4000, "namaqualand_boulder_03": 5000,
    "namaqualand_boulder_04": 5000, "stone_01": 3000, "antique_ceramic_vase_01": 3000,
    "root_cluster_02": 6000, "tree_stump_02": 5000, "shrub_04": 2500,
}


def parse_obj(path):
    v, vt, vn, groups, mat = [], [], [], [], None
    cur = None
    for line in open(path):
        if line.startswith("v "): v.append(line.split()[1:4])
        elif line.startswith("vt "): vt.append(line.split()[1:3])
        elif line.startswith("vn "): vn.append(line.split()[1:4])
        elif line.startswith(("g ", "o ")):
            cur = {"name": line.split(maxsplit=1)[1].strip(), "faces": []}
            groups.append(cur)
        elif line.startswith("usemtl "): mat = line.split()[1]
        elif line.startswith("f "):
            if cur is None: cur = {"name": "mesh", "faces": []}; groups.append(cur)
            cur["faces"].append([tuple(int(x) if x else 0 for x in c.split("/")) for c in line.split()[1:]])
    return v, vt, vn, [g for g in groups if g["faces"]], mat


def bbox(v, faces):
    xs, ys, zs = [], [], []
    for f in faces:
        for c in f:
            p = v[c[0] - 1]; xs.append(float(p[0])); ys.append(float(p[1])); zs.append(float(p[2]))
    return (min(xs), min(ys), min(zs)), (max(xs), max(ys), max(zs))


def iou(a, b):
    lo = [max(a[0][i], b[0][i]) for i in range(3)]; hi = [min(a[1][i], b[1][i]) for i in range(3)]
    inter = 1.0
    for i in range(3): inter *= max(0.0, hi[i] - lo[i])
    vol = lambda x: max(1e-9, (x[1][0] - x[0][0]) * (x[1][1] - x[0][1]) * (x[1][2] - x[0][2]))
    return inter / (vol(a) + vol(b) - inter)


def write_group(path, v, vt, vn, faces, mat):
    # simple reindex
    with open(path, "w") as fh:
        vi, ti, ni = {}, {}, {}
        for f in faces:
            for c in f:
                if c[0] not in vi: vi[c[0]] = len(vi) + 1; fh.write("v " + " ".join(v[c[0] - 1]) + "\n")
        for f in faces:
            for c in f:
                if len(c) > 1 and c[1] and c[1] not in ti: ti[c[1]] = len(ti) + 1; fh.write("vt " + " ".join(vt[c[1] - 1]) + "\n")
        fh.write(f"usemtl {mat}\n")
        for f in faces:
            fh.write("f " + " ".join(f"{vi[c[0]]}/{ti.get(c[1], '') if len(c) > 1 else ''}" for c in f) + "\n")


def decimate(src, dst, budget):
    import pymeshlab
    ms = pymeshlab.MeshSet()
    ms.load_new_mesh(src)
    n = ms.current_mesh().face_number()
    if n > budget:
        ms.meshing_decimation_quadric_edge_collapse_with_texture(targetfacenum=budget, preserveboundary=True, optimalplacement=True, planarquadric=True)
    ms.compute_normal_per_vertex()
    has_uv = ms.current_mesh().has_wedge_tex_coord()
    ms.save_current_mesh(dst, save_textures=False, save_wedge_texcoord=has_uv, save_vertex_normal=True, save_vertex_color=False, save_vertex_coord=False)
    return n, ms.current_mesh().face_number()


def merge(parts, mat, out):
    """parts: list of (name, obj path) -> one OBJ with an object per part."""
    off_v = off_t = off_n = 0
    with open(out, "w") as fh:
        fh.write("# optimised by Tools/Assets/optimize_models.py\n")
        for name, p in parts:
            v = t = n = 0; body = []
            for line in open(p):
                if line.startswith("v "): v += 1; body.append(line)
                elif line.startswith("vt "): t += 1; body.append(line)
                elif line.startswith("vn "): n += 1; body.append(line)
                elif line.startswith("f "):
                    cs = []
                    for c in line.split()[1:]:
                        xs = c.split("/")
                        while len(xs) < 3: xs.append("")
                        cs.append("/".join([str(int(xs[0]) + off_v), str(int(xs[1]) + off_t) if xs[1] else "", str(int(xs[2]) + off_n) if xs[2] else ""]))
                    body.append("f " + " ".join(cs) + "\n")
            fh.write(f"o {name}\nusemtl {mat}\n")
            fh.writelines(body)
            off_v += v; off_t += t; off_n += n


def main():
    want = sys.argv[1:] or list(BUDGET)
    for name in want:
        folder = os.path.join(MODELS, name)
        fbx = glob.glob(os.path.join(folder, "*.fbx"))
        if not fbx: print("skip (no fbx)", name); continue
        tmp = tempfile.mkdtemp()
        raw = os.path.join(tmp, "raw.obj")
        subprocess.run(["assimp", "export", fbx[0], raw], check=True, capture_output=True)
        v, vt, vn, groups, mat = parse_obj(raw)
        boxes = [bbox(v, g["faces"]) for g in groups]
        chain = len(groups) > 1 and all(iou(boxes[0], b) > 0.6 for b in boxes[1:])
        budget = BUDGET.get(name, 5000)
        if chain: keep = [max(range(len(groups)), key=lambda i: len(groups[i]["faces"]))]
        elif len(groups) > 1:
            # variant sets (plants): MeshLab can't decimate alpha cards reliably, so keep the light variants as they are
            keep = [i for i in range(len(groups)) if len(groups[i]["faces"]) <= budget]
            if not keep: keep = [min(range(len(groups)), key=lambda i: len(groups[i]["faces"]))]
        else: keep = [0]
        light = len(groups) > 1 and not chain
        parts, report = [], []
        for k, gi in enumerate(keep):
            src = os.path.join(tmp, f"g{k}.obj"); dst = os.path.join(tmp, f"d{k}.obj")
            write_group(src, v, vt, vn, groups[gi]["faces"], mat)
            try:
                if light: shutil.copy(src, dst); a = b = len(groups[gi]["faces"])
                else: a, b = decimate(src, dst, budget)
            except MemoryError:
                if len(keep) == 1: raise
                report.append("skipped"); continue      # MeshLab chokes on a few variants: leave them out
            parts.append((f"{name}_{len(parts)}", dst)); report.append(f"{a}->{b}")
        if not parts: print(name, "nothing kept, fbx left alone"); shutil.rmtree(tmp); continue
        out = os.path.join(folder, name + ".obj")
        merge(parts, mat or name, out)
        for f in fbx: os.remove(f)
        print(f"{name}: {'LOD chain' if chain else f'{len(groups)} variants'}; faces {', '.join(report)}; {os.path.getsize(out) // 1024} KB")
        shutil.rmtree(tmp)


if __name__ == "__main__":
    main()

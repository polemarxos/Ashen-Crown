"""Root travel of each one-shot Mixamo clip: hips (right, forward) displacement in metres at 1.8 m tall,
17 samples over the clip. Usage: python3 -I rootcurves.py <anims_dir> <loops.txt> <out.json>"""
import sys, os, json, math
import bpy
d, loopsf, out = sys.argv[1:4]
loops = set(open(loopsf).read().split())
res = {}
for f in sorted(os.listdir(d)):
    if not f.lower().endswith('.fbx'): continue
    name = f[:-4]
    if name in loops: continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try: bpy.ops.import_scene.fbx(filepath=os.path.join(d, f), automatic_bone_orientation=False)
    except Exception as e: print('ERR', f, e); continue
    arm = next((o for o in bpy.context.scene.objects if o.type == 'ARMATURE'), None)
    if not arm or not arm.animation_data or not arm.animation_data.action: continue
    f0, f1 = map(int, arm.animation_data.action.frame_range)
    sc = bpy.context.scene
    def P(n):
        pb = arm.pose.bones.get('mixamorig:' + n); return arm.matrix_world @ pb.head
    sc.frame_set(f0)
    h0 = P('Hips'); head = P('Head'); foot = min(P('LeftFoot').z, P('RightFoot').z)
    height = (head.z - foot) + 0.12
    k = 1.8 / height if height > 0.5 else 1.0
    pts = []
    for i in range(17):
        fr = f0 + (f1 - f0) * i / 16.0
        sc.frame_set(int(fr), subframe=fr - int(fr))
        h = P('Hips')
        pts.append((round((h.x - h0.x) * k, 3), round(-(h.y - h0.y) * k, 3)))
    travel = math.hypot(*pts[-1]); peak = max(math.hypot(*p) for p in pts)
    if peak < 0.25: continue
    res[name] = pts
    print(f"{name:22} end {travel:.2f} m  peak {peak:.2f} m")
json.dump(res, open(out, 'w'))

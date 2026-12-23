"""Travel of in-place Mixamo clips (starts, stops, pivots downloaded "in place"): the body moves as fast as the
planted foot slides back under the hips. Integrates the lower foot's backward speed into a (right, forward) travel
curve, 17 samples, metres at 1.8 m tall, same format as rootcurves.py.
Usage: python3 -I stancecurves.py <anims_dir> <names,comma> <out.json>"""
import sys, os, json, math
import bpy
d, names, out = sys.argv[1], sys.argv[2].split(','), sys.argv[3]
res = {}
for name in names:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(d, name + '.fbx'), automatic_bone_orientation=False)
    arm = next((o for o in bpy.context.scene.objects if o.type == 'ARMATURE'), None)
    f0, f1 = map(int, arm.animation_data.action.frame_range)
    sc = bpy.context.scene
    def P(n):
        pb = arm.pose.bones.get('mixamorig:' + n); return arm.matrix_world @ pb.head
    sc.frame_set(f0)
    head = P('Head'); foot0 = min(P('LeftFoot').z, P('RightFoot').z)
    k = 1.8 / ((head.z - foot0) + 0.12)
    prev = None; pos = [0.0, 0.0]; track = []
    for fr in range(f0, f1 + 1):
        sc.frame_set(fr)
        L, R, H = P('LeftToeBase'), P('RightToeBase'), P('Hips')
        st = L if L.z < R.z else R
        rel = (st.x - H.x, -(st.y - H.y))
        if prev is not None and abs(L.z - R.z) > 0.005:
            # the planted foot moving back (relative to the hips) = the body moving forward
            pos[0] -= (rel[0] - prev[0]) * k; pos[1] -= (rel[1] - prev[1]) * k
        prev = rel
        track.append(tuple(pos))
    n = len(track); pts = []
    for i in range(17):
        x = (n - 1) * i / 16.0; a = int(x); b = min(n - 1, a + 1); t = x - a
        pts.append((round(track[a][0] * (1 - t) + track[b][0] * t, 3), round(track[a][1] * (1 - t) + track[b][1] * t, 3)))
    res[name] = pts
    print(f"{name:20} frames {n} travel {math.hypot(*pts[-1]):.2f} m  ({pts[4]} {pts[8]} {pts[12]})")
json.dump(res, open(out, 'w'))

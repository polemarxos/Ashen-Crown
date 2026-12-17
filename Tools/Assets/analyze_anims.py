"""Measure every Mixamo animation FBX: length, hips travel (direction, in place or not), loop fit, hand speed peak.
Usage: python -I analyze_anims.py <packs_dir> <out.json>"""
import sys, os, json, math
import bpy

packs, out = sys.argv[1], sys.argv[2]
res = {}

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

for pack in sorted(os.listdir(packs)):
    pdir = os.path.join(packs, pack)
    for f in sorted(os.listdir(pdir)):
        if not f.lower().endswith('.fbx') or 'Vanguard' in f:
            continue
        clear()
        try:
            bpy.ops.import_scene.fbx(filepath=os.path.join(pdir, f), automatic_bone_orientation=False)
        except Exception as e:
            res[pack + '/' + f] = {'error': str(e)}
            continue
        arm = next((o for o in bpy.context.scene.objects if o.type == 'ARMATURE'), None)
        if not arm or not arm.animation_data or not arm.animation_data.action:
            res[pack + '/' + f] = {'error': 'no action'}
            continue
        act = arm.animation_data.action
        f0, f1 = act.frame_range
        f0, f1 = int(f0), int(f1)
        sc = bpy.context.scene
        fps = sc.render.fps / sc.render.fps_base
        def P(name):
            pb = arm.pose.bones.get('mixamorig:' + name)
            return arm.matrix_world @ pb.head if pb else None
        hips, hR, hL, fl, fr = [], [], [], [], []
        yaw = []
        for fr_ in range(f0, f1 + 1):
            sc.frame_set(fr_)
            hips.append(tuple(P('Hips')))
            hR.append(tuple(P('RightHand')))
            hL.append(tuple(P('LeftHand')))
            fl.append(tuple(P('LeftFoot')))
            fr.append(tuple(P('RightFoot')))
            pb = arm.pose.bones.get('mixamorig:Hips')
            m = arm.matrix_world @ pb.matrix
            fwd = m.col[2]  # hips local Z
            yaw.append(math.degrees(math.atan2(fwd[0], -fwd[1])))
        # Blender: Z up, Mixamo forward = -Y after import
        dx = hips[-1][0] - hips[0][0]; dy = hips[-1][1] - hips[0][1]; dz = hips[-1][2] - hips[0][2]
        n = len(hips)
        dur = (n - 1) / fps
        travel = math.hypot(dx, dy)
        # direction in character terms: forward = -Y
        fwdv, rightv = -dy, dx
        ang = math.degrees(math.atan2(rightv, fwdv)) if travel > 0.05 else None
        # loop fit: hands/feet relative to hips, first vs last
        def rel(a, b): return tuple(a[i] - b[i] for i in range(3))
        def d(a, b): return math.sqrt(sum((a[i] - b[i]) ** 2 for i in range(3)))
        loopErr = max(d(rel(x[0], hips[0]), rel(x[-1], hips[-1])) for x in (hR, hL, fl, fr))
        # peak right/left hand speed relative to hips
        def peak(h):
            best, bt = 0, 0
            for i in range(1, n):
                v = d(rel(h[i], hips[i]), rel(h[i - 1], hips[i - 1])) * fps
                if v > best: best, bt = v, i / max(1, n - 1)
            return round(best, 2), round(bt, 3)
        minHip = min(h[2] for h in hips)
        yawd = yaw[-1] - yaw[0]
        yawd = (yawd + 180) % 360 - 180
        res[pack + '/' + f] = {
            'frames': n, 'dur': round(dur, 3), 'travel': round(travel, 2), 'speed': round(travel / dur, 2) if dur > 0 else 0,
            'dir': None if ang is None else round(ang), 'dz': round(dz, 2), 'hip0': round(hips[0][2], 2), 'hipMin': round(minHip, 2),
            'loopErr': round(loopErr, 3), 'peakR': peak(hR), 'peakL': peak(hL), 'turn': round(yawd),
        }
        print(pack, f, res[pack + '/' + f], flush=True)

json.dump(res, open(out, 'w'), indent=1)

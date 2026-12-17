"""Extract each Mixamo character's embedded textures to PNG and write a material manifest.
Usage: python -I extract_chars.py <in_dir> <out_tex_dir> <manifest.json>"""
import sys, os, json
import bpy

src, outdir, manifest = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(outdir, exist_ok=True)
man = {}
for f in sorted(os.listdir(src)):
    if not f.lower().endswith('.fbx') or 'Vanguard' in f:
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(src, f))
    key = os.path.splitext(f)[0]
    slug = ''.join(ch for ch in key.title() if ch.isalnum())[:24]
    mats = {}
    meshes = []
    for o in bpy.context.scene.objects:
        if o.type != 'MESH':
            continue
        meshes.append({'name': o.name, 'mats': [s.material.name if s.material else None for s in o.material_slots],
                       'verts': len(o.data.vertices)})
        for s in o.material_slots:
            m = s.material
            if not m or m.name in mats or not m.use_nodes:
                continue
            tex = {}
            for n in m.node_tree.nodes:
                if n.type != 'TEX_IMAGE' or not n.image:
                    continue
                img = n.image
                nm = os.path.basename(bpy.path.abspath(img.filepath) or img.name).lower()
                kind = 'normal' if 'normal' in nm else 'specular' if ('spec' in nm) else 'glow' if ('glow' in nm or 'emis' in nm) else 'gloss' if ('gloss' in nm or 'rough' in nm) else 'opacity' if ('opac' in nm or 'alpha' in nm or 'transp' in nm) else 'diffuse' if ('diff' in nm or 'albedo' in nm or 'color' in nm) else 'other:' + nm
                base = os.path.splitext(os.path.basename(nm))[0]
                out = f"{slug}_{''.join(ch for ch in base if ch.isalnum() or ch == '_')}.png"
                p = os.path.join(outdir, out)
                if not os.path.exists(p):
                    try:
                        if img.packed_file is None and not os.path.exists(bpy.path.abspath(img.filepath)):
                            continue
                        img.filepath_raw = p
                        img.file_format = 'PNG'
                        img.save()
                    except Exception as e:
                        print('save fail', f, img.name, e)
                        continue
                tex[kind] = out
                links = [l.to_socket.name for l in m.node_tree.links if l.from_node == n]
                tex[kind + '_socket'] = links
            mats[m.name] = tex
    # skeleton height
    arm = next((o for o in bpy.context.scene.objects if o.type == 'ARMATURE'), None)
    h = None
    if arm:
        b = arm.pose.bones.get('mixamorig:Neck')
        if b: h = round((arm.matrix_world @ b.head)[2], 3)
    man[key] = {'slug': slug, 'meshes': meshes, 'materials': mats, 'neck': h,
                'bones': len(arm.data.bones) if arm else 0}
    print(key, json.dumps(man[key]), flush=True)
json.dump(man, open(manifest, 'w'), indent=1)

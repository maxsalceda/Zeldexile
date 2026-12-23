import bpy, sys
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k52.blend')
for o in bpy.data.objects:
    print('OBJ', o.name, o.type, 'pai', o.parent.name if o.parent else None, 'loc', tuple(round(v,3) for v in o.location), 'rot', tuple(round(v,3) for v in o.rotation_euler), 'esc', tuple(round(v,3) for v in o.scale))
    if o.type == 'MESH':
        me = o.data
        print('   v', len(me.vertices), 'f', len(me.polygons), 'uv', [u.name for u in me.uv_layers], 'cores', [c.name for c in me.color_attributes], 'mats', [(m.name if m else None) for m in me.materials], 'grupos', len(o.vertex_groups), 'mods', [(m.type, getattr(m,'object',None) and m.object.name) for m in o.modifiers], 'chaves', me.shape_keys and len(me.shape_keys.key_blocks))
        import collections
        print('   faces por material', collections.Counter(p.material_index for p in me.polygons))
        print('   liso', sum(p.use_smooth for p in me.polygons), 'auto', me.use_auto_smooth, 'normais custom', me.has_custom_normals)
    if o.type == 'ARMATURE':
        print('   ossos', len(o.data.bones), 'deform', sum(b.use_deform for b in o.data.bones))
for m in bpy.data.materials:
    imgs = [n.image.filepath for n in (m.node_tree.nodes if m.use_nodes else []) if n.type == 'TEX_IMAGE' and n.image]
    print('MAT', m.name, imgs)

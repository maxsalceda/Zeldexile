import bpy, sys, glob
bpy.ops.wm.read_factory_settings(use_empty=True)
f=sys.argv[sys.argv.index('--')+1]
(bpy.ops.import_scene.fbx if f.endswith('fbx') else bpy.ops.import_scene.gltf)(filepath=f)
for o in sorted(bpy.data.objects,key=lambda o:o.name):
    if any(k in o.name for k in ('Escudo','Arma','Arco','Pulso','Cotovelo','Dedos')):
        d=[round(v*1000) for v in o.dimensions]; p=[round(v*1000) for v in o.matrix_world.translation]
        print('PECA',o.name,'|',o.type,'| pai',o.parent.name if o.parent else '-','| pos mm',p,'| tam',d)

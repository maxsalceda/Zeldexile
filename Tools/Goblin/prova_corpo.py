import bpy, sys, os, math, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import gob_sdf as G
from mathutils import Vector
OUT="D:/19 - Zeldexile/Builds/goblin/"
bpy.ops.wm.read_factory_settings(use_empty=True); t=time.time()
v,f=G.polygonize(.005); print("malha",len(v),len(f),round(time.time()-t,1),"s")
me=bpy.data.meshes.new("corpo"); me.from_pydata(v.tolist(),[],f.tolist()); me.update(); o=bpy.data.objects.new("corpo",me); sc=bpy.context.scene; sc.collection.objects.link(o)
for p in me.polygons: p.use_smooth=True
for s in (-1,1):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=16,radius=G.EYE_R,location=(s*G.EYE[0],G.EYE[1],G.EYE[2]))
sc.render.engine='BLENDER_WORKBENCH'; sh=sc.display.shading; sh.light='STUDIO'; sh.show_cavity=True; sh.cavity_type='BOTH'; sh.color_type='SINGLE'; sh.single_color=(.5,.62,.36); sh.show_shadows=True
cam=bpy.data.cameras.new("c"); co=bpy.data.objects.new("c",cam); sc.collection.objects.link(co); sc.camera=co; cam.type='ORTHO'; sc.render.resolution_x=sc.render.resolution_y=600
H=Vector((0,-.10,1.0)); C=Vector((0,-.02,.62)); W=Vector(G.WRIST+G.HD*.06)
L=[("f",0,0,C,1.36),("q",35,8,C,1.36),("l",90,0,C,1.36),("c",180,0,C,1.36),("rf",0,0,H,.62),("rq",35,5,H,.62),("rl",90,0,H,.62),("m",60,0,W,.32)]
for n,a,e,c,s in L:
    a,e=math.radians(a),math.radians(e); d=Vector((math.sin(a)*math.cos(e),-math.cos(a)*math.cos(e),math.sin(e))); co.location=c+d*5; co.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler(); cam.ortho_scale=s
    sc.render.filepath=OUT+f"p_{n}.png"; bpy.ops.render.render(write_still=True)

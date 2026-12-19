# Checks whether a skinless Mixamo armature still fits the mesh it was rigged from: imports both, and prints where
# key joints sit (world, meters) against the mesh's extent, so the mesh can be skinned to it locally.
# blender -b --factory-startup -P Tools/Blender/compare_rig_mesh.py -- armature.fbx mesh.fbx
import sys

import bpy
from mathutils import Vector

arm_path, mesh_path = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=arm_path)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
bpy.ops.import_scene.fbx(filepath=mesh_path)
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
pts = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
print("MESH min", tuple(round(c, 3) for c in lo), "max", tuple(round(c, 3) for c in hi))
for name in ("Hips", "Head", "HeadTop_End", "LeftHand", "RightHand", "LeftHandMiddle3", "LeftFoot", "LeftToe_End", "LeftArm"):
    b = next((b for b in arm.data.bones if b.name.split(":")[-1] == name), None)
    if b is None:
        continue
    rest = arm.matrix_world @ b.head_local
    print("REST", name, tuple(round(c, 3) for c in rest))

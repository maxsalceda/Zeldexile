"""Blender 3.6+ / import the measured Zeldexile walk as an editable action.

Run WalkBlenderExportTests in Unity PlayMode with a unique ZX_TAG, then run
blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/import_walk.py -- FILE.zxwalk
The companion .blend is self contained. Re-run with a new tag to preserve edits.
"""
import struct
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector
import numpy as np


def read_capture(stream):
    def integer():
        return struct.unpack("<i", stream.read(4))[0]

    def label():
        return stream.read(integer()).decode("utf8")

    def array(size, dtype="<f4"):
        return np.frombuffer(stream.read(size * np.dtype(dtype).itemsize), dtype=dtype)

    def vertices():
        # Unity +Z forward, +Y up. Swap Y/Z and reverse triangle winding.
        return np.ascontiguousarray(array(3 * count).reshape(-1, 3)[:, (0, 2, 1)])

    def pose():
        return [(Vector((x, z, y)), Quaternion((w, -a, -c, -b)).normalized())
                for x, y, z, w, a, b, c in array(7 * len(nodes)).reshape(-1, 7)]

    if integer() != 1:
        raise ValueError("Unknown walk format")
    nodes = [(label(), integer()) for _ in range(integer())]
    rest = pose()
    count = integer()
    xyz, uv = vertices(), array(2 * count).reshape(-1, 2)
    weights = array(count * 4, [("bone", "<i4"), ("weight", "<f4")]).reshape(-1, 4)
    faces = array(integer(), "<i4").reshape(-1, 3)[:, ::-1]
    shapes = [(label(), vertices()) for _ in range(integer())]
    length, fps = integer(), integer()
    frames = []
    for t in range(length):
        frames.append((array(1)[0], pose(), array(len(shapes))))
        if t == 0:
            witness = array(3 * len(xyz[::31])).reshape(-1, 3)[:, (0, 2, 1)]
    if stream.read():
        raise ValueError("Unexpected data after motion")
    return nodes, rest, xyz, uv, weights, faces, shapes, frames, fps, witness


def skeleton(nodes, rest):
    arm = bpy.data.armatures.new("Esqueleto do herói")
    obj = bpy.data.objects.new("Herói • marcha", arm)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    created = []
    for i, (name, parent) in enumerate(nodes):
        bone = arm.edit_bones.new(name)
        bone.head = rest[i][0]
        children = [k for k, (_, p) in enumerate(nodes) if i == p]
        if parent >= 0:
            bone.parent = created[parent]
        if children:
            child = next((k for k in children if nodes[k][0] in ("Spine", "Neck") or
                          nodes[k][0].endswith("Middle1")), children[0])
            bone.tail = rest[child][0]
        else:
            bone.tail = bone.head + (bone.head - bone.parent.head).normalized() * 0.02
        if bone.length < 0.001:
            bone.tail = bone.head + Vector((0, 0, 0.02))
        created.append(bone)
    bpy.ops.object.mode_set(mode="OBJECT")
    arm.display_type = "STICK"
    obj.show_in_front = True
    return obj


def hero(armature, nodes, xyz, uv, weights, faces, shapes):
    mesh = bpy.data.meshes.new("Superfície ajustada")
    mesh.from_pydata(xyz.tolist(), [], faces.tolist())
    mesh.update()
    mesh.polygons.foreach_set("use_smooth", np.ones(len(faces), dtype=bool))
    texture = mesh.uv_layers.new(name="UV")
    texture.data.foreach_set("uv", uv[faces.ravel()].ravel())
    obj = bpy.data.objects.new("Aventureiro", mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = armature
    obj.modifiers.new("Pele", "ARMATURE").object = armature
    groups = [obj.vertex_groups.new(name=name) for name, _ in nodes]
    for i, row in enumerate(weights):
        for bone, weight in row:
            if weight > 0:
                groups[bone].add([i], float(weight), "REPLACE")

    obj.shape_key_add(name="Base")
    for name, points in shapes:
        key = obj.shape_key_add(name=name, from_mix=False)
        key.data.foreach_set("co", points.ravel())
        key.slider_min, key.slider_max = -2.0, 2.0

    material = bpy.data.materials.new("Traje de viagem")
    material.use_nodes = True
    tree = material.node_tree
    node = tree.nodes.new("ShaderNodeTexImage")
    texture = Path(__file__).resolve().parents[2] / "Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/heroi_meshy_cor.png"
    node.image = bpy.data.images.load(str(texture))
    node.image.pack()
    node.location = (-380, 300)
    tree.nodes.active = node
    surface = tree.nodes.get("Principled BSDF")
    tree.links.new(node.outputs["Color"], surface.inputs["Base Color"])
    surface.inputs["Roughness"].default_value = 0.88
    mesh.materials.append(material)
    return obj


def animate(scene, arm, skin, nodes, rest, frames, fps):
    # Keep the measured joint offsets. A Unity bone's local Y axis need not
    # follow its child, so transfer its change from rest into the edit basis.
    neutral = [arm.data.bones[name].matrix_local for name, _ in nodes]
    axes = [rot.inverted() @ m.to_quaternion() for (_, rot), m in zip(rest, neutral)]
    controls = [arm.pose.bones[name] for name, _ in nodes]
    keys = skin.data.shape_keys
    periods = np.unwrap([float(f[0]) for f in frames], period=1.0)
    samples = 2.0 / float(np.median(np.diff(periods)))
    count = round(samples)
    if count >= len(frames):
        raise ValueError("Capture shorter than two cycles")
    scene.render.fps, scene.render.fps_base = fps, samples / count
    scene.frame_start, scene.frame_end = 1, count
    scene.timeline_markers.new("Ciclo 1", frame=1)
    scene.timeline_markers.new("Ciclo 2", frame=1 + count // 2)
    for t in range(count + 1):
        source = (t % count) * samples / count
        i = int(source)
        blend = source - i
        _, before, a = frames[i]
        _, after, b = frames[i + 1]
        global_pose = []
        for j, (_, parent) in enumerate(nodes):
            p = before[j][0].lerp(after[j][0], blend)
            q = before[j][1].slerp(after[j][1], blend) @ axes[j]
            m = Matrix.Translation(p) @ q.to_matrix().to_4x4()
            global_pose.append(m)
            if parent >= 0:
                m = neutral[parent] @ global_pose[parent].inverted() @ m
            local = neutral[j].inverted() @ m
            bone = controls[j]
            rotation = local.to_quaternion()
            if t and rotation.dot(bone.rotation_quaternion) < 0.0:
                rotation.negate()
            bone.rotation_quaternion = rotation
            bone.keyframe_insert("rotation_quaternion", frame=t + 1, group=bone.name)
            if parent < 0:
                bone.location = local.translation
                bone.keyframe_insert("location", frame=t + 1, group=bone.name)
        for k, value in enumerate(a + (b - a) * blend):
            key = keys.key_blocks[k + 1]
            key.value = float(value)
            key.keyframe_insert("value", frame=t + 1)
    for owner, name in [(arm, "Marcha • corpo"), (keys, "Marcha • articulações e cabelo")]:
        action = owner.animation_data.action
        action.name = name
        for curve in action.fcurves:
            for point in curve.keyframe_points:
                point.interpolation = "LINEAR"
    scene.frame_set(1)
    return samples / fps


def stage(scene, duration):
    # A moving ruler beneath the in-place loop makes foot slip easy to spot.
    def material(name, color):
        mat = bpy.data.materials.new(name)
        mat.diffuse_color = (*color, 1)
        return mat

    bpy.ops.mesh.primitive_plane_add(size=100, location=(0, 0, -0.001))
    floor = bpy.context.object
    floor.name = "Chão"
    floor.data.materials.append(material("Ardósia", (0.19, 0.26, 0.33)))
    distance = duration * 1.6
    verts, faces = [], []
    for i in range(-24, 48):
        y = i * distance / 16
        for sign in (-1, 1):
            x = sign * 0.28
            tip = x + sign * (0.22 if i % 4 == 0 else 0.065)
            face = tuple(range(len(verts), len(verts) + 4))
            faces.append(face if sign > 0 else face[::-1])
            verts.extend([(x, y, 0), (tip, y, 0), (tip, y + 0.009, 0), (x, y + 0.009, 0)])
    marks = bpy.data.meshes.new("Régua")
    marks.from_pydata(verts, [], faces)
    obj = bpy.data.objects.new("Referência de passo", marks)
    bpy.context.collection.objects.link(obj)
    marks.materials.append(material("Marcações", (0.56, 0.72, 0.78)))
    obj.keyframe_insert("location", index=1, frame=1)
    obj.location.y = -distance
    obj.keyframe_insert("location", index=1, frame=scene.frame_end + 1)
    for point in obj.animation_data.action.fcurves[0].keyframe_points:
        point.interpolation = "LINEAR"
    obj.animation_data.action.name = "Marcha • velocidade do solo"
    for name, position in [("Perfil", (4, 0, 1.1)), ("Frente", (0, 4, 1.1)),
                           ("Costas", (0, -4, 1.1)), ("Três quartos", (4, 2.3, 1.45))]:
        bpy.ops.object.camera_add(location=position)
        cam = bpy.context.object
        cam.name = name
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = 2.65
        cam.rotation_euler = (Vector((0, 0, 0.88)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.camera = cam
    # Fast textured inspection in the viewport, soft contact shadows on F12.
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 3
    scene.world = bpy.data.worlds.new("Ambiente")
    scene.world.color = (0.34, 0.41, 0.5)
    for name, position, power, tint in [
        ("Luz principal", (1.5, 2.7, 4), 260, (1, 0.9, 0.76)),
        ("Preenchimento", (3, -1.4, 2), 85, (0.63, 0.81, 1)),
        ("Recorte", (-2.1, -2.2, 3), 245, (0.82, 0.92, 1))]:
        bpy.ops.object.light_add(type="AREA", location=position)
        light = bpy.context.object
        light.name = name
        light.rotation_euler = (Vector((0, 0, 1)) - light.location).to_track_quat("-Z", "Y").to_euler()
        light.data.energy, light.data.color, light.data.size = power, tint, 2.8
    scene.render.resolution_x, scene.render.resolution_y = 1200, 960
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Standard"
    scene.unit_settings.system = "METRIC"
    for area in bpy.context.screen.areas:
        if area.type != "VIEW_3D":
            continue
        space = area.spaces.active
        space.overlay.show_overlays = False
        space.region_3d.view_distance = 2.6
        space.region_3d.view_location = (0, 0, 0.88)
        space.region_3d.view_rotation = scene.camera.rotation_euler.to_quaternion()
        space.region_3d.view_perspective = "CAMERA"
        for shading in [space.shading, scene.display.shading]:
            shading.light = "STUDIO"
            shading.studio_light = "paint.sl"
            shading.color_type = "TEXTURE"
            shading.show_cavity = True
            shading.cavity_type = "WORLD"
            shading.show_shadows = False
            shading.show_specular_highlight = False


if __name__ == "__main__":
    source = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
    output = source.with_suffix(".blend")
    if output.exists():
        raise FileExistsError(output)
    with source.open("rb") as stream:
        nodes, rest, xyz, uv, weights, faces, shapes, frames, fps, witness = read_capture(stream)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    arm = skeleton(nodes, rest)
    body = hero(arm, nodes, xyz, uv, weights, faces, shapes)
    duration = animate(scene, arm, body, nodes, rest, frames, fps)
    stage(scene, duration)
    scene.frame_set(1)
    evaluated = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
    result = np.array([evaluated.data.vertices[i].co[:] for i in range(0, len(xyz), 31)])
    error = np.linalg.norm(result - witness, axis=1) * 1000
    print(f"Walk {scene.frame_end} frames, {len(nodes)} bones, {len(shapes)} shapes. "
          f"Vertex check {len(error)} points, mean/max {error.mean():.3f}/{error.max():.3f} mm")
    if not error.mean() < 2:
        raise ValueError("Skin reconstruction error")
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.wm.save_as_mainfile(filepath=str(output), compress=True)

"""Abre um modelo (GLB/FBX/BLEND) no Blender, anota os números e fotografa de vários lados.

Uso:
  blender -b --factory-startup -P Tools/Kaya/ver_modelo.py -- <modelo> <pasta de saída> [nome] [--so-numeros]

Salva <nome>-cor-<vista>.png (textura sem luz), <nome>-forma-<vista>.png (só a forma, em matcap) e
<nome>-numeros.json. As vistas: frente, costas, esquerda, direita, 3-4, rosto, rosto-perfil, rosto-3-4,
mao-e, mao-d, pes, tronco, alto.
"""
import bpy, sys, os, json, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = os.path.abspath(argv[0]), os.path.abspath(argv[1])
name = argv[2] if len(argv) > 2 and not argv[2].startswith("--") else os.path.splitext(os.path.basename(src))[0]
only_numbers = "--so-numeros" in argv
os.makedirs(out, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
ext = os.path.splitext(src)[1].lower()
if ext in (".glb", ".gltf"):
    bpy.ops.import_scene.gltf(filepath=src)
elif ext == ".fbx":
    bpy.ops.import_scene.fbx(filepath=src)
elif ext == ".blend":
    bpy.ops.wm.open_mainfile(filepath=src)
else:
    raise SystemExit("formato não suportado: " + ext)

meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and not o.hide_render]
if not meshes:
    raise SystemExit("nenhuma malha no arquivo")

# ---------- números ----------
def world_bounds(objs):
    lo = Vector((1e9, 1e9, 1e9)); hi = Vector((-1e9, -1e9, -1e9))
    deps = bpy.context.evaluated_depsgraph_get()
    for o in objs:
        ev = o.evaluated_get(deps)
        me = ev.to_mesh()
        mw = ev.matrix_world
        for v in me.vertices:
            p = mw @ v.co
            for i in range(3):
                lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
        ev.to_mesh_clear()
    return lo, hi

def islands(me):
    parent = list(range(len(me.vertices)))
    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for e in me.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        if a != b:
            parent[a] = b
    roots = {}
    for i in range(len(parent)):
        r = find(i)
        roots[r] = roots.get(r, 0) + 1
    return sorted(roots.values(), reverse=True)

lo, hi = world_bounds(meshes)
info = {"arquivo": src, "malhas": [], "limites_min": list(lo), "limites_max": list(hi), "tamanho": list(hi - lo)}
for o in meshes:
    me = o.data
    me.calc_loop_triangles()
    isl = islands(me)
    boundary = sum(1 for e in me.edges if False)
    # arestas de borda (faces abertas)
    counts = {}
    for p in me.polygons:
        for k in p.edge_keys:
            counts[k] = counts.get(k, 0) + 1
    open_edges = sum(1 for c in counts.values() if c == 1)
    nonmanifold = sum(1 for c in counts.values() if c > 2)
    mats = []
    for m in me.materials:
        if not m:
            continue
        texs = []
        if m.use_nodes:
            for n in m.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    texs.append({"nome": n.image.name, "tamanho": list(n.image.size)})
        mats.append({"nome": m.name, "texturas": texs})
    info["malhas"].append({
        "nome": o.name, "vertices": len(me.vertices), "triangulos": len(me.loop_triangles),
        "ilhas": len(isl), "maiores_ilhas": isl[:8], "arestas_abertas": open_edges,
        "arestas_nao_manifold": nonmanifold, "uv": [u.name for u in me.uv_layers],
        "cores_de_vertice": [c.name for c in me.color_attributes], "materiais": mats,
        "grupos_de_vertice": len(o.vertex_groups),
        "escala": list(o.scale), "rotacao": [math.degrees(a) for a in o.rotation_euler],
    })
arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
info["esqueletos"] = [{"nome": a.name, "ossos": len(a.data.bones)} for a in arms]
with open(os.path.join(out, name + "-numeros.json"), "w", encoding="utf-8") as f:
    json.dump(info, f, indent=1, ensure_ascii=False)
print("NUMEROS", json.dumps(info, ensure_ascii=False))
if only_numbers:
    raise SystemExit(0)

# ---------- fotos ----------
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.render.film_transparent = False
scene.display.render_aa = "16"
scene.display.shading.show_backface_culling = False
world = bpy.data.worlds.new("w"); scene.world = world
scene.view_settings.view_transform = "Standard"
size = hi - lo
H = size.z
cx, cy = (lo.x + hi.x) / 2, (lo.y + hi.y) / 2

cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

def look(pos, target, ortho=None, lens=85):
    cam.location = pos
    d = (Vector(target) - Vector(pos)).normalized()
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    if ortho:
        cam_data.type = "ORTHO"; cam_data.ortho_scale = ortho
    else:
        cam_data.type = "PERSP"; cam_data.lens = lens
    cam_data.clip_start = 0.01; cam_data.clip_end = 1000

# O glTF entra com a frente em -Y (o Blender converte +Z do glTF para -Y).
mid = Vector((cx, cy, lo.z + H / 2))
D = H * 4
head_z = hi.z - H * 0.075
head = Vector((cx, cy, head_z))
views = {
    "frente": (mid + Vector((0, -D, 0)), mid, H * 1.08, (900, 1400)),
    "costas": (mid + Vector((0, D, 0)), mid, H * 1.08, (900, 1400)),
    "esquerda": (mid + Vector((D, 0, 0)), mid, H * 1.08, (900, 1400)),
    "direita": (mid + Vector((-D, 0, 0)), mid, H * 1.08, (900, 1400)),
    "3-4": (mid + Vector((D * 0.6, -D * 0.8, 0)), mid, H * 1.08, (900, 1400)),
    "rosto": (head + Vector((0, -D, 0)), head, H * 0.22, (1200, 1200)),
    "rosto-perfil": (head + Vector((D, 0, 0)), head, H * 0.22, (1200, 1200)),
    "rosto-3-4": (head + Vector((D * 0.6, -D * 0.8, 0)), head, H * 0.22, (1200, 1200)),
    "tronco": (Vector((cx, cy - D, lo.z + H * 0.68)), Vector((cx, cy, lo.z + H * 0.68)), H * 0.5, (1200, 1200)),
    "alto": (mid + Vector((0, -0.01, D)), mid, max(size.x, size.y) * 1.1, (1200, 900)),
}
# mãos e pés: acha os vértices das pontas e fotografa de frente, de trás, de cima e de fora
def cluster(test):
    pts = []
    for o in meshes:
        mw = o.matrix_world
        for v in o.data.vertices:
            p = mw @ v.co
            if test(p):
                pts.append(p)
    if not pts:
        return None
    c = Vector((0, 0, 0))
    for p in pts:
        c += p
    return c / len(pts)

xr = hi.x - H * 0.10
xl = lo.x + H * 0.10
for tag, c, side in (("mao-e", cluster(lambda p: p.x > xr), 1), ("mao-d", cluster(lambda p: p.x < xl), -1)):
    if c is None:
        continue
    s_ = H * 0.17
    views[tag + "-frente"] = (c + Vector((0, -D, 0)), c, s_, (1000, 1000))
    views[tag + "-costas"] = (c + Vector((0, D, 0)), c, s_, (1000, 1000))
    views[tag + "-cima"] = (c + Vector((0, -0.001, D)), c, s_, (1000, 1000))
    views[tag + "-fora"] = (c + Vector((side * D, 0, 0)), c, s_, (1000, 1000))
    views[tag + "-baixo"] = (c + Vector((0, -0.001, -D)), c, s_, (1000, 1000))
foot = cluster(lambda p: p.z < lo.z + H * 0.05)
if foot is not None:
    views["pes-frente"] = (foot + Vector((0, -D, D * 0.5)), foot, H * 0.30, (1200, 900))
    views["pes-cima"] = (foot + Vector((0, -0.001, D)), foot, H * 0.30, (1200, 900))
    views["pes-lado"] = (foot + Vector((D, 0, D * 0.2)), foot, H * 0.30, (1200, 900))
only = [a_[7:] for a_ in argv if a_.startswith("--so=")]
if only:
    keep = set(",".join(only).split(","))
    views = {k: v for k, v in views.items() if any(k.startswith(x) for x in keep)}

def shoot(mode):
    sh = scene.display.shading
    if mode == "cor":
        sh.light = "FLAT"; sh.color_type = "TEXTURE"
        world.color = (0.5, 0.5, 0.5)
    else:
        sh.light = "MATCAP"; sh.color_type = "SINGLE"; sh.single_color = (0.8, 0.8, 0.8)
        try:
            sh.studio_light = "clay_brown.exr"
        except Exception:
            pass
        sh.show_cavity = True; sh.cavity_type = "BOTH"
        sh.curvature_ridge_factor = 1.0; sh.curvature_valley_factor = 1.0
    for tag, (pos, target, ortho, res) in views.items():
        look(pos, target, ortho=ortho)
        scene.render.resolution_x, scene.render.resolution_y = res
        scene.render.filepath = os.path.join(out, "%s-%s-%s.png" % (name, mode, tag))
        bpy.ops.render.render(write_still=True)

shoot("cor")
shoot("forma")
print("FOTOS em", out)

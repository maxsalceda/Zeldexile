"""Folhas de revisão do Troll: calcula o clipe (tro_anima) e fotografa quadros seguidos, de dois lados ou de perto.
Uso: blender -b Builds/troll/troll.blend --python Tools/Troll/tro_tiras.py -- <clipe> [--n 8] [--t 0.9,1.05] [--vistas ladoD,frente]
     [--res 420] [--cols 4] [--mede] [--onde] [--plano] [--nome _x]        (sem clipe: o modelo parado de quatro lados)
     [--livre -80,-10,braco_D,.5[,x,y,z]]   cria a vista 'livre': azimute, elevação, osso a seguir, largura do quadro em metros e,
                                            se quiser, um desvio do alvo em metros (eixos do modelo: x esquerda dele, -y frente, z cima)
     [--noosso]                     a vista 'livre' gira junto com o osso (azimute, elevação e desvio valem no quadro dele em repouso): o rosto de quem dorme de cabeça baixa
     [--solido]                     sem a pintura, com as dobras marcadas: para separar defeito de malha de defeito de textura
     [--cor arquivo.png]            troca a pintura do corpo por esse arquivo (a bancada tro_pinta_ve.py grava Builds/troll/exp_cor.png)
     [--lod]                        mostra as malhas de longe (troll_lod, troll_pecas_lod) em vez das de perto
     [--traco]                      com o traço do jogo (as costas dos triângulos, escuras, 3,5 mm mais longe de quem olha): o que aparece escuro no meio do corpo são costas à vista (ver tro_versos.py)
Vistas: ladoD, ladoE, frente, costas, q34, cima, rosto, rostoL, maoD, maoDb, maoE, pes, tanga, tronco, troncoF, pega1..6 (as de perto seguem o osso).
'--onde' escreve, em cada quadro, onde estão ombros, cabeça, mãos e pegada, em (x, frente, z), para acertar as chaves."""
import bpy, math, os, sys
from subprocess import call
from mathutils import Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
import tro_anima as A
arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def op(nome, padrao): return arg[arg.index(nome) + 1] if nome in arg else padrao
clipe = arg[0] if arg and arg[0] in A.CLIPES else None; res = int(op('--res', 420)); cols = int(op('--cols', 4)); n = int(op('--n', 8))
sc = bpy.context.scene; ro = bpy.data.objects['troll_rig']; A.carrega(ro); sc.render.fps = A.FPS; ro.animation_data_create()
for b in ro.pose.bones: b.rotation_mode = 'QUATERNION'
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name.startswith('troll'): some = o.name == 'troll_medida' or o.name.endswith('_lod') != ('--lod' in arg); o.hide_render = some; o.hide_set(some)
for i in bpy.data.images: i.alpha_mode = 'NONE'
if op('--cor', ''): im_ = bpy.data.images['troll_cor']; im_.filepath = os.path.abspath(op('--cor', '')); im_.reload(); im_.alpha_mode = 'NONE'      # outra pintura do corpo, para olhar antes de refazer o rig (tro_pinta_ve.py)
TRACO = []
if '--traco' in arg:                                # o traço do jogo, como o desenha o passe de contorno do Goblin.shader: as costas de cada triângulo, escuras, 3,5 mm mais longe de quem olha
    import numpy as np                              # e deslocadas de lado pela normal (7,8 mm vezes o peso do traço de cada canto). Depende de onde está a câmera: refaz-se a cada foto (casco)
    mt = bpy.data.materials.new('casco'); mt.diffuse_color = (.04, .035, .035, 1)
    for o in [bpy.data.objects[n_] for n_ in ('troll', 'troll_pecas')]:
        me_ = o.data; li = np.zeros(len(me_.loops), int); me_.loops.foreach_get('vertex_index', li); peso = np.ones(len(li)); cl = me_.color_attributes.get('traco')
        if cl is not None: cor = np.zeros(len(cl.data) * 4); cl.data.foreach_get('color', cor); cor = cor.reshape(-1, 4)[:, 0]; peso = cor if cl.domain == 'CORNER' else cor[li]
        ax = o.copy(); ax.data = me_.copy(); ax.name = o.name + '_normal'; sc.collection.objects.link(ax); ax.hide_render = True      # a mesma malha 1 mm para fora: depois dos ossos, a diferença é a normal que o jogo usa
        for v in ax.data.vertices: v.co = v.co + v.normal * .001
        TRACO.append((o, ax, li, peso, [list(range(p_.loop_start + p_.loop_total - 1, p_.loop_start - 1, -1)) for p_ in me_.polygons], mt))


def casco(d):
    """O traço do jogo nesta pose, para quem olha da direção d. O que aparece escuro no meio do corpo são costas à vista sem nada de frente a menos de 3,5 mm para as tapar."""
    dg = bpy.context.evaluated_depsgraph_get(); d = np.array(d); feitos = []
    def pos(x):
        xe = x.evaluated_get(dg); m = xe.to_mesh(); a = np.zeros(len(m.vertices) * 3); m.vertices.foreach_get('co', a); xe.to_mesh_clear(); M = np.array(x.matrix_world); return a.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
    for o, ax, li, peso, faces, mt in TRACO:
        P = pos(o); N = pos(ax) - P; N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); lado = N - np.outer(N @ d, d); L = np.linalg.norm(lado, axis=1, keepdims=True)
        lado = np.where(L > 1e-6, lado / np.maximum(L, 1e-9), 0.); Q = P[li] - d * .0035 + lado[li] * (.0078 * peso * (1.22 - .52 * np.clip(N[li, 2] * .5 + .5, 0, 1)))[:, None]
        m = bpy.data.meshes.new('casco'); m.from_pydata(Q.tolist(), [], faces); m.materials.append(mt); c = bpy.data.objects.new('casco', m); sc.collection.objects.link(c); c.display.show_shadows = False; feitos.append(c)
    return feitos


sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_shadows = True; sh.shadow_intensity = .35
sc.display.light_direction = (.45, .45, .77); sh.show_object_outline = True; sh.object_outline_color = (.06, .05, .05); sc.view_settings.view_transform = 'Standard'; sc.view_settings.exposure = 1.1; sh.show_backface_culling = True
if '--plano' in arg: sh.light = 'FLAT'; sh.show_shadows = False                 # luz chapada: para conferir a pintura e os olhos sem a sombra da sobrancelha
w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.27, .31, .35); sh.background_type = 'WORLD'
bpy.ops.mesh.primitive_plane_add(size=16); m = bpy.data.materials.new('chao'); m.diffuse_color = (.36, .34, .29, 1); bpy.context.object.data.materials.append(m)
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; sc.render.resolution_x = sc.render.resolution_y = res; cam.clip_end = 80
CENTRO = dict(morrer=((0, 1.0, 1.15), 5.0), dormir=((0, .3, .95), 3.4), despertar=((0, .2, 1.15), 3.8), ataque_1=((0, -.7, 1.7), 5.2), ataque_2=((0, -.5, 1.4), 4.8), notar=((0, -.2, 1.6), 4.6),
              correr=((0, -.3, 1.45), 4.2)).get(clipe, ((0, -.25, 1.3), 3.6))
#        azimute, elevação, alvo (ponto, ou osso a seguir), escala
VISTAS = dict(ladoD=(-80, 5, None, None), ladoE=(80, 5, None, None), frente=(18, 8, None, None), costas=(160, 10, None, None), q34=(-42, 12, None, None), cima=(0, 82, None, None),
              rosto=(14, 0, 'cabeca', .9), rostoL=(-80, 0, 'cabeca', .9), maoD=(-60, 15, 'arma', .9), maoDb=(110, -25, 'arma', .9), maoE=(50, 10, 'mao_E', 1.0), pes=(-30, 12, (0, -.1, .25), 1.6), tanga=(-35, 5, (0, 0, 1.0), 1.7),
              tronco=(-70, 6, 'coluna2', 2.0), troncoF=(20, 6, 'coluna2', 2.0),
              pega1=(-95, 8, 'arma', .5), pega2=(-10, 12, 'arma', .5), pega3=(85, 5, 'arma', .5), pega4=(175, 10, 'arma', .5), pega5=(-60, 70, 'arma', .5), pega6=(120, -45, 'arma', .5))
DESVIO = Vector((0, 0, 0))
if op('--livre', ''): az, el, osso, esc, *dv = op('--livre', '').split(','); VISTAS['livre'] = (float(az), float(el), osso, float(esc)); DESVIO = Vector([float(x) for x in dv]) if dv else DESVIO
if '--solido' in arg: sh.color_type = 'SINGLE'; sh.single_color = (.62, .66, .70); sh.show_cavity = True; sh.cavity_type = 'BOTH'; sh.show_shadows = False
fs = []


def foto(nome, vista, rotulo):
    az, el, alvo, esc = VISTAS[vista]; bpy.context.view_layer.update()
    gira = None
    if isinstance(alvo, str) and vista == 'livre' and '--noosso' in arg:                # a câmera e o desvio giram com o osso (para olhar o rosto de quem dorme de cabeça baixa)
        pb = ro.pose.bones[alvo]; gira = (ro.matrix_world @ pb.matrix).to_3x3() @ (ro.matrix_world @ pb.bone.matrix_local).to_3x3().inverted()
    if alvo is None: alvo, esc = CENTRO
    elif isinstance(alvo, str): alvo = ro.matrix_world @ ro.pose.bones[alvo].head + ((gira @ DESVIO if gira else DESVIO) if vista == 'livre' else Vector((0, 0, 0)))
    az, el = math.radians(az), math.radians(el); d = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))); d = (gira @ d).normalized() if gira else d; co.location = Vector(alvo) + d * 14; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.ortho_scale = esc
    cs = casco(d[:]) if TRACO else []
    f = os.path.join(A.OUT, f'{nome}_{os.getpid()}.png'); sc.render.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f + '::' + rotulo)
    for c in cs: m = c.data; bpy.data.objects.remove(c); bpy.data.meshes.remove(m)


if clipe:
    f, T, laco = A.CLIPES[clipe]; medir = '--mede' in arg
    if medir: A.prepara_medida()
    ac, nq = A.grava(ro, clipe, f, T, laco, medir); ro.animation_data.action = ac
    tempos = [float(x) for x in op('--t', '').split(',') if x] or [T * i / (n if laco else n - 1) for i in range(n)]
    vistas = op('--vistas', 'ladoD,frente').split(',')
    for v in vistas:
        for t in tempos:
            x = t * A.FPS; sc.frame_set(int(x), subframe=x % 1); foto(f't_{clipe}_{v}_{t:.2f}', v, f'{t:.2f}')
            if '--onde' in arg and v == vistas[0]:
                P = {b: ro.matrix_world @ ro.pose.bones[b].head for b in ('braco_E', 'braco_D', 'cabeca', 'mao_E', 'mao_D', 'arma', 'ponta', 'coxa_E', 'canela_E', 'canela_D', 'torax')}
                print(f'[onde] {clipe} {t:.2f} ' + ' '.join(f'{b} ({p.x:.2f} {-p.y:.2f} {p.z:.2f})' for b, p in P.items()))
    saida = f'folha_{clipe}' + op('--nome', '')
else:
    for b in ('palpebra_E', 'palpebra_D'): ro.pose.bones[b].scale = A.palp(1)
    for i, v in enumerate(('frente', 'ladoD', 'costas', 'q34')): foto(f'm_{i}', v, v)
    saida = 'folha_modelo'
call(['python', os.path.join(AQUI, 'tro_folha.py'), os.path.join(A.OUT, saida + '.jpg'), str(cols), str(res)] + fs)
for f in fs: os.remove(f.split('::')[0])
print('[tiras]', os.path.join(A.OUT, saida + '.jpg'))

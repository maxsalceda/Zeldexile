"""O bastão do Bugio Ruivo: uma vara de araucária com as duas pontas de nó de pinho (o nó da araucária, a madeira mais
dura da mata), amarradas com cipó. A ferrugem da lua entrou por uma das pontas. Malha própria, presa ao osso `bastao`,
com textura própria (alfa: 1 = brilho da ferrugem, 0 = madeira).
Chamado por bug_rig.py; `faz` cria o objeto e pinta Builds/bugio/bastao_cor.png."""
import math, os
import numpy as np
import bpy

MEIO = .775          # metade do comprimento, na escala do modelo
W, H = 256, 1024     # a volta da vara em x, o comprimento em y; a faixa da direita (x > .80) guarda o cipó
VOLTA = .78


def raio(s):
    """Raio da vara em s (-1 = coice, 1 = ponta): fina no meio, nó grosso e facetado nas pontas."""
    a = abs(s); r = .0165 + .0022 * math.sin(s * 9 + 1.3) * math.exp(-a)
    if a > .76: r = .0165 + (.034 - .0165) * min(1., (a - .76) / .035) ** .7
    if a > .93: r *= 1 - .30 * ((a - .93) / .07) ** 2
    for c in (-.49, .18, .55): r += .0040 * math.exp(-((s - c) / .018) ** 2)
    return r


def faz(ro, centro, saida):
    vs, fs, uvs = [], [], []
    def anel(s, r, dx, dy, n, faceta):
        for k in range(n):
            a = 2 * math.pi * k / n; q = r * (1 + faceta * math.sin(k * 2.7 + s * 23))
            vs.append((centro[0] + dx + q * math.cos(a), centro[1] + dy + q * math.sin(a), centro[2] + s * MEIO))
    n = 10; pas = sorted(set([-1, -.985, -.955, -.93, -.90, -.86, -.82, -.795, -.775, -.76, -.51, -.49, -.47, .16, .18, .20, .53, .55, .57] + [round(-.70 + .1 * i, 3) for i in range(15)] + [.76, .775, .795, .82, .86, .90, .93, .955, .985, 1]))
    for s in pas:
        a = abs(s); torto = (.005 * math.sin(s * 3.1 + .4), .004 * math.sin(s * 2.3 + 1.9))
        anel(s, raio(s) * (.55 if a == 1 else 1), *torto, n, .10 if a > .78 else .03)
    for j in range(len(pas) - 1):
        for k in range(n):
            a, b = j * n + k, j * n + (k + 1) % n; fs.append((a, b, b + n, a + n))
            u0, u1 = VOLTA * k / n, VOLTA * (k + 1) / n; v0, v1 = (pas[j] + 1) / 2, (pas[j + 1] + 1) / 2; uvs.append(((u0, v0), (u1, v0), (u1, v1), (u0, v1)))
    for j, vira in ((0, True), (len(pas) - 1, False)):
        f = [j * n + k for k in range(n)]; fs.append(tuple(reversed(f)) if vira else tuple(f)); v = .004 if vira else .996
        uvs.append(tuple((.05 + .6 * k / n, v) for k in range(n)))
    # voltas de cipó: junto aos nós e no meio, onde as mãos seguram
    def cipo(s0, voltas, passo, grosso):
        m = voltas * 9; ini = len(vs); lados = 5
        for i in range(m + 1):
            a = 2 * math.pi * i / 9; s = s0 + passo * i / 9; r = raio(s) + grosso * .55; cx = .005 * math.sin(s * 3.1 + .4); cy = .004 * math.sin(s * 2.3 + 1.9)
            for q in range(lados):
                b = 2 * math.pi * q / lados; rr = r + grosso * math.cos(b)
                vs.append((centro[0] + cx + rr * math.cos(a), centro[1] + cy + rr * math.sin(a), centro[2] + s * MEIO + grosso * math.sin(b)))
        for i in range(m):
            for q in range(lados):
                a, b = ini + i * lados + q, ini + i * lados + (q + 1) % lados; fs.append((a, a + lados, b + lados, b))
                u0, u1 = .82 + .16 * q / lados, .82 + .16 * (q + 1) / lados; v0, v1 = (i % 60) / 60, ((i % 60) + 1) / 60; uvs.append(((u0, v0), (u0, v1), (u1, v1), (u1, v0)))
    for s0 in (-.765, .712): cipo(s0, 4, .0135, .0050)
    for s0 in (-.36, .30): cipo(s0, 3, .0125, .0042)
    me = bpy.data.meshes.new('bastao'); me.from_pydata(vs, [], fs); uv = me.uv_layers.new(name='UVMap')
    for f, c in zip(me.polygons, uvs):
        f.use_smooth = True
        for li, x in zip(f.loop_indices, c): uv.data[li].uv = x
    me.validate(); me.update()
    o = bpy.data.objects.new('bastao', me); bpy.context.scene.collection.objects.link(o); o.parent = ro
    o.vertex_groups.new(name='bastao').add(range(len(vs)), 1., 'REPLACE'); o.modifiers.new('rig', 'ARMATURE').object = ro
    pinta(os.path.join(saida, 'bastao_cor.png'))
    mat = bpy.data.materials.new('bastao'); mat.use_nodes = True; t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images['bastao_cor']
    mat.node_tree.links.new(t.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color']); me.materials.append(mat)
    print('[bug] bastao', len(fs), 'faces,', round(2 * MEIO, 2), 'm do modelo')


def pinta(arq):
    """Dois a três tons de borda nítida e traço de caneta, como o resto da arte (nada de degradê)."""
    rng = np.random.default_rng(7); y, x = np.mgrid[0:H, 0:W]; u = x / (W * VOLTA); s = y / H * 2 - 1; vol = 2 * np.pi * u
    base, luz, som, traco = np.array([.57, .40, .245]), np.array([.67, .49, .31]), np.array([.41, .27, .165]), np.array([.20, .12, .085])
    C = np.broadcast_to(base, (H, W, 3)).copy()
    veio = np.sin(vol * 2 + 1.6 * np.sin(s * 7.3)) + .55 * np.sin(vol * 3 + s * 19 + .7)
    C[veio > .95] = luz; C[veio < -.85] = som
    for k in range(16):                                              # riscos compridos de caneta
        c, s0, comp = rng.uniform(0, 2 * np.pi), rng.uniform(-.72, .60), rng.uniform(.07, .20); eixo = c + .16 * np.sin(s * 11 + k)
        d = np.abs((vol - eixo + np.pi) % (2 * np.pi) - np.pi); m = np.clip(1 - np.abs((s - s0 - comp / 2) / (comp / 2)), 0, 1); C[d < .085 * np.sqrt(m)] = traco
    for c in (-.49, .18, .55):                                       # nós da vara
        C[np.abs(s - c) < .013 + .004 * np.sin(vol * 2 + c * 9)] = som; C[np.abs(np.abs(s - c) - .016 - .003 * np.sin(vol * 3)) < .0025] = traco
    no = np.abs(s) > .775                                            # nó de pinho: vinho escuro, encerado, com anéis
    pinho, plu, pso = np.array([.44, .185, .115]), np.array([.61, .29, .165]), np.array([.27, .105, .085]); a = np.abs(s)
    esc = np.sin(vol * 5 + np.floor((a - .775) / .036) * np.pi) * .5 + ((a - .775) / .036) % 1.
    C[no] = pinho; C[no & (esc > .98)] = plu; C[no & (esc < .10)] = pso
    C[no & (np.abs(((a - .775) / .036 + .16 * np.sin(vol * 5 + np.floor((a - .775) / .036) * np.pi)) % 1. - .5) > .455)] = traco
    alfa = np.zeros((H, W))
    # ferrugem da lua: três veios que sobem da ponta, com borda de crosta
    for c, amp, f in ((.9, .30, 21), (2.9, .24, 27), (4.9, .34, 17)):
        d = np.abs((vol - c - amp * np.sin(s * f) - .12 * np.sin(s * 71) + np.pi) % (2 * np.pi) - np.pi); m = np.clip((s - .80) / .14, 0, 1)
        C[(d < .30 * m) & (s > .80)] = (.25, .07, .06); q = (d < .115 * m) & (s > .82); C[q] = (.98, .30, .16); alfa[q] = 1.
    ci = x / W > .80; f = (x / W - .80) / .20
    C[ci] = (.36, .41, .18); C[ci & (f < .30)] = (.50, .55, .26); C[ci & (f > .72)] = (.22, .26, .12); alfa[ci] = 0
    C[ci & ((y + (f * 40).astype(int)) % 57 < 3)] = (.15, .17, .09)
    im = bpy.data.images.new('bastao_cor', W, H, alpha=True); im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(np.dstack([C, alfa]).astype(np.float32).ravel()); im.filepath_raw = arq; im.file_format = 'PNG'; im.save()

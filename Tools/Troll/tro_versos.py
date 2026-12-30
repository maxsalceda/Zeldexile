"""As costas que o jogo mostraria em movimento. O tro_rig.py já vira os triângulos de costas para fora e dá verso às lâminas de palha que mostram as costas com o troll parado; aqui se
procuram as que só aparecem em movimento: dobras que a pele de ossos vira do avesso (o alto da tanga quando a coxa sobe, por exemplo) e que o traço do jogo pintaria de preto a cada passo.

Em poses dos catorze movimentos, mede como o jogo desenha o traço (as costas de cada triângulo, 3,5 mm mais longe de quem olha, tapadas só pelo que está de frente para quem olha), de 48
lados em que a câmera pode estar, com o corpo e as peças (boca, dentes, porrete) a tapar. Triângulo do corpo com 0,25 cm² ou mais que mostra as costas de 2 lados ou mais numa pose entra
na lista Tools/Troll/versos.json; o tro_rig.py lê a lista e dá a cada um um verso (uma cópia virada, com o mesmo peso), e o preto some.

Há um segundo caso, que o verso sozinho não resolve: o triângulo que a pele de ossos vira do avesso (os vértices de cima e de baixo seguem ossos diferentes e trocam de lugar). Ele fica de
costas para quem olha, mas as normais dos vértices, que os ossos levam e o jogo usa para deslocar o traço de lado, continuam de frente; o preto dele desliza então para o lado em que a
superfície se afasta e aparece por cima do próprio verso. Esses vão para a segunda lista do mesmo arquivo ("avessos"), e o tro_rig.py tira deles (e do verso deles) o deslocamento de lado:
o preto fica exatamente atrás, tapado.

Uso (o `bash Tools/Troll/tudo.sh --versos` faz tudo: mede, soma à lista, refaz o rig e repete até não achar mais):
  blender -b Builds/troll/troll.blend --python Tools/Troll/tro_versos.py -- <clipe> ... [--n 16] [--parte 0/2] [--saida parte.json] [--onde 5]     mede; --parte k/n só uma pose em cada n, a partir da k (para medir em paralelo); --onde diz os piores de cada pose e de que lados se veem
  blender -b --python Tools/Troll/tro_versos.py -- --junta parte1.json parte2.json ...                                             soma as partes ao versos.json
A lista só cresce; para recomeçar (malha nova do Meshy, cirurgia mudada), apague o arquivo. Quem mudar um movimento roda de novo: uma pose nova pode mostrar outras costas."""
import bpy, json, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI); LISTA = os.path.join(AQUI, 'versos.json')
arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def op(nome, padrao): return arg[arg.index(nome) + 1] if nome in arg else padrao
def le(c, q='versos'): return [tuple(round(float(x), 4) for x in p) for p in json.load(open(c, encoding='utf-8')).get(q, [])] if os.path.exists(c) else []
if '--junta' in arg:
    antes = {q: set(le(LISTA, q)) for q in ('versos', 'avessos')}; tudo = {q: set(antes[q]) for q in antes}
    for c in arg[arg.index('--junta') + 1:]:
        for q in tudo: tudo[q].update(le(c, q))
    nota = ('Triângulos do corpo do troll que mostram as costas em movimento (centro em repouso, em metros, e a normal). "versos": o tro_rig.py dá um verso a cada um. "avessos": os que a pele de ossos '
            'vira do avesso; o tro_rig.py tira deles o deslocamento de lado do traço. Feita pelo tro_versos.py; não editar à mão.')
    linhas = lambda ps: ',\n'.join('  [%.4f, %.4f, %.4f, %.2f, %.2f, %.2f]' % p_ for p_ in sorted(ps))
    with open(LISTA, 'w', encoding='utf-8', newline='\n') as f: f.write('{"nota": ' + json.dumps(nota, ensure_ascii=False) + ',\n "versos": [\n' + linhas(tudo['versos']) + '\n ],\n "avessos": [\n' + linhas(tudo['avessos']) + '\n ]}\n')
    print('[versos] lista: tinha', len(antes['versos']), 'e', len(antes['avessos']), 'do avesso | agora', len(tudo['versos']), 'e', len(tudo['avessos']), '| novos', sum(len(tudo[q] - antes[q]) for q in tudo)); sys.exit()
import tro_anima as A
clipes = [a for a in arg if a in A.CLIPES]; N = int(op('--n', 16)); saida = op('--saida', None); ONDE = int(op('--onde', 0)); PARTE, PARTES = (int(x) for x in op('--parte', '0/1').split('/')); AMIN, ALISTA = .05, .25
LARG = .0078; BARI = np.array([(1 / 3, 1 / 3, 1 / 3), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6)])      # a largura do traço no Goblin.shader, em metros; onde se olha o preto deslocado
ro = bpy.data.objects['troll_rig']; A.carrega(ro); B = A.B; ossos = list(A.OSSOS); ib = {b: i for i, b in enumerate(ossos)}
def malha(nome):
    o = bpy.data.objects[nome]; me = o.data; me.calc_loop_triangles(); nomes = [g.name for g in o.vertex_groups]; W = np.zeros((len(me.vertices), len(ossos)))
    for v in me.vertices:
        for g in v.groups:
            if nomes[g.group] in ib: W[v.index, ib[nomes[g.group]]] = g.weight
    P = np.array([(o.matrix_world @ v.co)[:] for v in me.vertices]); sem = W.sum(1) < 1e-6
    if sem.any(): raise SystemExit('[versos] %s tem %d vértices sem peso' % (nome, sem.sum()))
    return me, W / W.sum(1, keepdims=True), np.concatenate([P, np.ones((len(P), 1))], 1), np.array([t.vertices[:] for t in me.loop_triangles])
me, Wc, Phc, Tc_ = malha('troll'); _, Wp, Php, Tp = malha('troll_pecas'); nb = len(Tc_); T = np.concatenate([Tc_, Tp + len(Phc)]); Tl = [tuple(int(i) for i in t) for t in T]
at = me.attributes.get('verso'); gem = np.zeros(len(me.vertices), bool)
if at is not None: at.data.foreach_get('value', gem)
P0 = Phc[:, :3].copy(); at = me.attributes.get('co0')                                      # a lista guarda os triângulos pelo lugar de antes de as abas da tanga ganharem o arco (tro_abas.py)
if at is not None: at.data.foreach_get('vector', (co_ := np.empty(len(P0) * 3, np.float32))); P0 = co_.reshape(-1, 3).astype(float)
gemeo = gem[Tc_].all(1); C0 = P0[Tc_].mean(1); N0 = np.cross(P0[Tc_[:, 1]] - P0[Tc_[:, 0]], P0[Tc_[:, 2]] - P0[Tc_[:, 0]]); N0 /= np.maximum(np.linalg.norm(N0, axis=1, keepdims=True), 1e-12)
NV0 = np.array([v.normal[:] for v in me.vertices]); Rc = np.ones((nb, 3)); cl = me.color_attributes.get('traco')        # a normal de cada vértice e o peso do traço em cada canto, como vão para o jogo
if cl is not None and cl.domain == 'CORNER': cor_ = np.zeros(len(cl.data) * 4); cl.data.foreach_get('color', cor_); Rc = cor_.reshape(-1, 4)[:, 0][np.array([t.loops[:] for t in me.loop_triangles])]
par = np.arange(nb)                                                                       # o verso responde pela frente dele: é ela que está na lista
if gemeo.any():
    from mathutils.kdtree import KDTree
    kd = KDTree(int((~gemeo).sum())); fr_ = np.where(~gemeo)[0]
    for k in fr_: kd.insert(C0[k], int(k))
    kd.balance()
    for k in np.where(gemeo)[0]:
        perto = [j for _, j, _ in kd.find_range(C0[k], 8e-4) if N0[j] @ N0[k] < -.5]
        if perto: par[k] = min(perto, key=lambda j: float(np.linalg.norm(C0[j] - C0[k])))
dono = lambda k: ossos[int(np.argmax(Wc[Tc_[k]].sum(0)))]; chave = lambda k: tuple(np.round(C0[par[k]], 4).tolist()) + tuple(np.round(N0[par[k]], 2).tolist())
AZEL = [(a, e) for e in (-12, 12, 38) for a in np.arange(16) * 22.5 + 7]                  # de onde se olha: azimute a partir da frente dele, para a esquerda dele; elevação
VISTAS = np.array([(math.cos(math.radians(e)) * math.sin(math.radians(a)), -math.cos(math.radians(e)) * math.cos(math.radians(a)), math.sin(math.radians(e))) for a, e in AZEL])
def costas(Pt, Nt):
    """Por triângulo do corpo: de quantos lados o jogo lhe mostra as costas, a área preta média na tela, a área e os lados; e, para os que a pele de ossos virou do avesso, de quantos
    lados o preto deslocado de lado aparece e a área dele."""
    arv = BVHTree.FromPolygons([tuple(p) for p in Pt], Tl); cr = np.cross(Pt[T[:, 1]] - Pt[T[:, 0]], Pt[T[:, 2]] - Pt[T[:, 0]]); ar = np.linalg.norm(cr, axis=1) / 2 * 1e4
    n = cr / np.maximum(np.linalg.norm(cr, axis=1, keepdims=True), 1e-12); C = Pt[T].mean(1); visto = np.zeros(nb, int); preto = np.zeros(nb); lados = {}; vistoB = np.zeros(nb, int); pretoB = np.zeros(nb); ladosB = {}
    contra = ((Nt[Tc_] * n[:nb, None, :]).sum(2) < -.1).sum(1) >= 2                         # a normal do triângulo contra a dos vértices dele: virado do avesso
    for i, v in enumerate(VISTAS):
        cos = n @ v; vv = Vector(v)
        def aberto(de):                                                                   # daqui até quem olha, nada de frente a tapar?
            for salto in range(12):
                h = arv.ray_cast(Vector(de), vv, 6.)
                if h[0] is None: return True
                if cos[h[2]] > 0 or any(cos[q[2]] > 0 for q in arv.find_nearest_range(h[0], 6e-5)): return False
                de = np.array(h[0]) + v * 2e-5
            return False
        for k in np.where((cos[:nb] < -.15) & (ar[:nb] > AMIN) & ~gemeo)[0]:
            if aberto(C[k] - v * .0035): visto[k] += 1; preto[k] -= cos[k] * ar[k]; lados.setdefault(int(k), []).append(i)
        for k in np.where((cos[:nb] < -.15) & (ar[:nb] > AMIN) & contra & ((Nt @ v)[Tc_].mean(1) > .1) & (Rc.max(1) > .02))[0]:
            ix = Tc_[k]; Nn = Nt[ix]; lado = Nn - np.outer(Nn @ v, v); ln = np.linalg.norm(lado, axis=1, keepdims=True); lado = np.where(ln > 1e-6, lado / np.maximum(ln, 1e-9), 0.)
            Q = Pt[ix] - v * .0035 + lado * (LARG * Rc[k] * (1.22 - .52 * np.clip(Nn[:, 2] * .5 + .5, 0, 1)))[:, None]; aq = -(np.cross(Q[1] - Q[0], Q[2] - Q[0]) @ v) / 2 * 1e4
            if aq < AMIN: continue                                                        # o deslocamento desvirou-o na tela: o jogo não o desenha
            livres = sum(aberto(b @ Q) for b in BARI)
            if livres: vistoB[k] += 1; pretoB[k] += aq * livres / len(BARI); ladosB.setdefault(int(k), []).append(i)
    return visto, preto / len(VISTAS), ar[:nb], lados, vistoB, pretoB / len(VISTAS), ladosB
achados = {}; avessos = {}; resumo = []; resumoB = []
for c in clipes:
    f, Tc, laco = A.CLIPES[c]; n_q = max(6, min(N, round(Tc / .125)))
    for t in (np.arange(n_q) * Tc / n_q if laco else np.linspace(0, Tc, n_q))[PARTE::PARTES]:
        p = f(float(t)); R, X = p.fk(); S = np.zeros((len(ossos), 4, 4))
        for j, b in enumerate(ossos): M = R[b] @ A.ESC(b, p.esc); S[j, :3, :3] = M; S[j, :3, 3] = X[b] - M @ B[b][0]; S[j, 3, 3] = 1
        Mc = np.einsum('vb,bij->vij', Wc, S); Pt = np.concatenate([np.einsum('vij,vj->vi', Mc, Phc)[:, :3], np.einsum('vij,vj->vi', np.einsum('vb,bij->vij', Wp, S), Php)[:, :3]])
        Nt = np.einsum('vij,vj->vi', Mc[:, :3, :3], NV0); Nt /= np.maximum(np.linalg.norm(Nt, axis=1, keepdims=True), 1e-12)
        visto, preto, ar, lados, vistoB, pretoB, ladosB = costas(Pt, Nt); q = np.where((visto >= 2) & (ar >= ALISTA))[0]; qb = np.where((vistoB >= 2) & (ar >= ALISTA))[0]; por = {}
        for k in np.where(preto + pretoB > 0)[0]: por[dono(k)] = por.get(dono(k), 0) + preto[k] + pretoB[k]
        for k in q: achados[chave(k)] = max(achados.get(chave(k), 0), float(preto[k]))
        for k in qb: avessos[chave(k)] = max(avessos.get(chave(k), 0), float(pretoB[k])); achados[chave(k)] = max(achados.get(chave(k), 0), float(pretoB[k]))        # o do avesso também precisa do verso, para ter o que o tape
        resumo.append(float(preto.sum())); resumoB.append(float(pretoB.sum()))
        print('[versos] %s t=%.3f: preto médio à vista %.1f cm² em %d triângulos, mais %.1f cm² de %d virados do avesso; para a lista %d (%.1f cm²) e %d do avesso; por osso %s' % (c, t, preto.sum(), (preto > 0).sum(), pretoB.sum(), (pretoB > 0).sum(),
              len(q), preto[q].sum(), len(qb), sorted(((b, round(float(x), 1)) for b, x in por.items()), key=lambda r: -r[1])[:6]), flush=True)
        for k in np.argsort(-preto)[:ONDE]:
            if preto[k] > 0: print('[versos]    %.2f cm² médios (área %.1f cm²), em repouso no ponto %s, osso %s, visto de %s' % (preto[k], ar[k], np.round(C0[k], 3).tolist(), dono(k), ' '.join('%.0f/%d' % AZEL[i] for i in lados[int(k)])), flush=True)
        for k in np.argsort(-pretoB)[:ONDE]:
            if pretoB[k] > 0: print('[versos]    do avesso: %.2f cm² médios (área %.1f cm²), em repouso no ponto %s, osso %s%s, visto de %s' % (pretoB[k], ar[k], np.round(C0[k], 3).tolist(), dono(k), ', verso' if gemeo[k] else '', ' '.join('%.0f/%d' % AZEL[i] for i in ladosB[int(k)])), flush=True)
print('[versos] %s: %d poses, preto médio %.1f cm², na pior pose %.1f cm²; do avesso %.1f cm², na pior %.1f cm²; triângulos para a lista %d e %d do avesso' % (' '.join(clipes), len(resumo), np.mean(resumo) if resumo else 0, max(resumo, default=0),
      np.mean(resumoB) if resumoB else 0, max(resumoB, default=0), len(achados), len(avessos)))
if saida:
    with open(saida, 'w', encoding='utf-8') as f_: json.dump(dict(versos=sorted(achados), avessos=sorted(avessos)), f_)

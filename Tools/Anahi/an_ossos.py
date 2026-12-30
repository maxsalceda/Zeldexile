"""Os ossos finos da Anahí: põe no esqueleto os de músculo e os do rosto que a58_ossos.py calculou e reparte o peso das malhas entre eles.
aplica() é chamada no fim de an_porte.aplica, então vale para o corpo e para TODA roupa dela, sem nada a fazer em cada exportador; rosto() e ficha() são só de a60.
Cada osso novo é filho do osso de quem toma o peso e não gira: parado no lugar dele, a malha é a de antes. Até 4 ossos por ponto, que é o que o jogo lê."""
import json, os
import numpy as np
RAIZ = 'D:/19 - Zeldexile'; ARQ = RAIZ + '/Tools/Anahi/ossos.json'; NPZ = RAIZ + '/Builds/anahi/a58_rosto.npz'
MINIMO = 4e-6                                                                    # o exportador joga fora o ponto da forma que não anda, e com ele a normal
ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
# sem BodyMuscles.cs no jogo ninguém moveria estes ossos e o rosto sairia parado: até lá só entram com ANAHI_OSSOS=1 (exportação para outra pasta)
LIGA = os.environ.get('ANAHI_OSSOS') == '1' or os.path.exists(RAIZ + '/Zeldexile/Assets/Zeldexile/Scripts/Runtime/Characters/BodyMuscles.cs')
def lista(): return json.load(open(ARQ, encoding='utf-8'))
def cria(arm, ossos):
    """ossos: (nome, pai, lugar). Ficam com o giro do pai, para o deslocamento do jogo ser o mesmo vetor nos dois lados"""
    import bpy; from mathutils import Matrix
    esc = arm.hide_get(); arm.hide_set(False); bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); E = arm.data.edit_bones
    for nome, pai, lugar in ossos:
        assert nome not in E, nome; p = E[pai]; b = E.new(nome); b.head = (0, 0, 0); b.tail = (0, .01, 0); b.parent = p; b.use_connect = False; m = p.matrix.to_3x3().normalized().to_4x4(); m.translation = lugar; b.matrix = m; b.length = .01; b.use_deform = True
    bpy.ops.object.mode_set(mode='OBJECT'); arm.hide_set(esc)
def campo(X, m):
    """quanto do peso do pai este músculo toma em cada ponto, de 0 a 1"""
    q = X - np.array(m['lugar']); ax = np.array(m['eixo']); ra, rc = m['raios']; a = q @ ax; d = (a / ra) ** 2 + ((q - np.outer(a, ax)) ** 2).sum(1) / rc ** 2
    return np.where(d < 1, (1 - np.minimum(d, 1)) ** 2, 0)
def lugar_livre(cabe, E, n, voltas=6):
    """1 onde há vaga, caindo até 0 em volta de quem não tem: sem isso o músculo parava de repente e marcava a pele"""
    r = cabe.astype(float); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)
    for _ in range(voltas): m = (np.bincount(E[:, 0], r[E[:, 1]], n) + np.bincount(E[:, 1], r[E[:, 0]], n)) / gr; r = np.minimum(r, .35 * r + .65 * m)
    return r
def reparte(X, F, W, g, ms, solta=.05):
    """W com as colunas dos músculos no fim. Quem já tem quatro ossos solta o quarto se ele pesa menos que solta"""
    n = len(X); W = W.astype(float).copy(); g = list(g); C = np.zeros((n, len(ms))); pai = np.array([g.index(m['pai']) if m['pai'] in g else -1 for m in ms])
    for j, m in enumerate(ms):
        if pai[j] >= 0: C[:, j] = campo(X, m) * ss(.04, .16, W[:, pai[j]])
    S = np.zeros_like(C)
    for p in set(pai[pai >= 0]): k = pai == p; S[:, k] = C[:, k].sum(1)[:, None]
    C /= np.maximum(S, 1); C[C < .01] = 0; toca = C.any(1); qt = (W > 0).sum(1); i = np.nonzero(toca & (qt >= 4))[0]
    if len(i):
        w = np.where(W[i] > 0, W[i], 9); k = w.argmin(1); v = w[np.arange(len(i)), k]; ok = v < solta; i, k, v = i[ok], k[ok], v[ok]; W[i, k] = 0; W[i, W[i].argmax(1)] += v
    qt = (W > 0).sum(1); vaga = np.maximum(4 - qt, 0); _, ju = np.unique(np.round(X / 1e-5).astype(np.int64), axis=0, return_inverse=True); ju = ju.ravel(); nu = ju.max() + 1
    Fu = ju[F]; E = np.unique(np.sort(np.concatenate([Fu[:, [0, 1]], Fu[:, [1, 2]], Fu[:, [2, 0]]]), 1), axis=0); E = E[E[:, 0] != E[:, 1]]; antes = (C * W[:, np.maximum(pai, 0)]).sum()
    # com v vagas ficam os v maiores, menos o tamanho do seguinte: quem sai da conta sai em zero
    tam = C * W[:, np.maximum(pai, 0)]; o = -np.sort(-tam, 1); R = np.zeros_like(C)
    for v in (1, 2, 3):
        cabe = np.ones(nu); np.minimum.at(cabe, ju, (vaga >= v).astype(float)); liv = lugar_livre(cabe, E, nu)[ju]; corte = lambda q: np.maximum(tam - (o[:, q][:, None] if q < o.shape[1] else 0), 0)
        R += (corte(v) - corte(v - 1)) * liv[:, None]
    R[R < 1e-3] = 0; k = (R > 0).sum(1) > vaga; R[k] = 0
    for j, p in enumerate(pai):
        if p >= 0: W[:, p] -= R[:, j]
    W = np.hstack([np.where(W < 1e-6, 0, W), R]); assert (W > 0).sum(1).max() <= 4 or (qt > 4).any(), (W > 0).sum(1).max(); return W, g + [m['osso'] for m in ms], R.sum() / max(antes, 1e-9), int(k.sum())
def grava(o, W, g):
    """só troca os grupos que mudaram"""
    import kaya_util as U
    W0, g0 = U.matriz_pesos(o)
    for j, nome in enumerate(g):
        col = W[:, j]; velho = W0[:, g0.index(nome)] if nome in g0 else np.zeros(len(W)); i = np.nonzero(np.abs(col - velho) > 1e-6)[0]
        if not len(i): continue
        gr = o.vertex_groups.get(nome) or o.vertex_groups.new(name=nome); zero = i[col[i] <= 0]
        if len(zero): gr.remove(zero.tolist())
        for v in i[col[i] > 0].tolist(): gr.add((v,), float(col[v]), 'REPLACE')
def aplica(arm):
    import bpy, kaya_util as U
    if not LIGA: print('[a60] ossos: desligados até o jogo ter BodyMuscles.cs'); return
    if not os.path.exists(ARQ): print('[a60] ossos: sem Tools/Anahi/ossos.json (rode a58_ossos.py); esqueleto como era'); return
    ms = lista()['musculos']; cria(arm, [(m['osso'], m['pai'], m['lugar']) for m in ms])
    malhas = [o for o in bpy.data.objects if o.type == 'MESH' and not o.name.endswith('Par') and len(o.data.vertices) and len(o.vertex_groups)]
    # corpo e rosto são uma pele só, cortada na base do pescoço: repartidos à parte, a emenda abria com o braço erguido
    pele = [o for o in malhas if o.name in ('Anahi_Corpo', 'Anahi_Rosto')]
    for grupo in ([pele] if pele else []) + [[o] for o in malhas if o not in pele]:
        L = [(U.co(o), U.tris(o)[0]) + tuple(U.matriz_pesos(o)) for o in grupo]; g = sorted({k for l in L for k in l[3]}); ini = np.cumsum([0] + [len(l[0]) for l in L]); W = np.zeros((ini[-1], len(g)))
        for a, (X, F, w, k) in zip(ini, L): W[a:a + len(X), [g.index(q) for q in k]] = w
        W2, g2, parte, perdeu = reparte(np.vstack([l[0] for l in L]), np.vstack([l[1] + a for a, l in zip(ini, L)]), W, g, ms, .05 if grupo is pele else .10)
        for o, a, b in zip(grupo, ini, ini[1:]):
            usa = int((W2[a:b, len(g):] > 0).any(0).sum())
            if usa: grava(o, W2[a:b], g2); print('[a60] ossos: %-28s %2d músculos, %3.0f%% do peso pedido (%d pontos sem vaga)' % (o.name, usa, 100 * parte, perdeu))
def rosto(arm, o):
    """os ossos do rosto: tomam o peso da cabeça, e cada forma fica só com o que eles não fazem"""
    if not LIGA or not os.path.exists(NPZ): return False
    import kaya_util as U
    z = np.load(NPZ); WF, B, nomes, formas = z['W'].astype(float), z['B'].astype(float), [str(s) for s in z['nomes']], [str(s) for s in z['formas']]; L = {r['osso']: r['lugar'] for r in lista()['rosto']}; cria(arm, [(k, 'Head', L[k]) for k in nomes])
    W, g = U.matriz_pesos(o); g = list(g); h = g.index('Head'); W = W.astype(float); assert len(W) == len(WF), 'o rosto mudou: rode a58_ossos.py'; WF *= np.minimum(1, W[:, h] / np.maximum(WF.sum(1), 1e-9))[:, None]
    # sob o queixo o pescoço e os músculos dele já ocupam vagas: saem os menores do rosto, e o que faziam volta sozinho na sobra da forma
    vaga = 4 - (W > 1e-6).sum(1); o_ = np.argsort(np.argsort(-WF, 1), 1); WF[o_ >= vaga[:, None]] = 0
    W[:, h] -= WF.sum(1); W[W < 1e-6] = 0
    W = np.hstack([W, WF]); assert (W > 0).sum(1).max() <= 4, (W > 0).sum(1).max(); grava(o, W, g + nomes); ch = o.data.shape_keys.key_blocks; X = U.co(o)
    for i, f in enumerate(formas):
        q = np.empty(len(X) * 3); ch[f].data.foreach_get('co', q); D = q.reshape(-1, 3) - X; R = D - WF @ B[i]; d, r = np.linalg.norm(D, axis=1), np.linalg.norm(R, axis=1); k = (r < MINIMO) & ((d > 1e-6) | (r > 1e-7)); R[k] = [0, 0, MINIMO]; R[(d <= 1e-6) & (r <= 1e-7)] = 0
        ch[f].data.foreach_set('co', (X + R).astype(np.float32).ravel())
    print('[a60] ossos: rosto com %d ossos em %d formas' % (len(nomes), len(formas))); return True
def ficha(d):
    """os movimentos, nos eixos do Unity (-x, z, -y), para o anahi_rig.json"""
    if not LIGA or not os.path.exists(ARQ): return
    un = lambda v: dict(x=round(float(-v[0]), 5), y=round(float(v[2]), 5), z=round(float(-v[1]), 5))
    d['musculos'] = [dict(osso=m['osso'], lado=m['lado'], move=[dict(sinal=s, v=un(v)) for s, v in m['move'].items()]) for m in lista()['musculos']]
    if os.path.exists(NPZ):
        z = np.load(NPZ); B = z['B']; d['rostoOssos'] = [str(s) for s in z['nomes']]; d['rostoFormas'] = [dict(forma=str(f), osso=np.nonzero(np.abs(B[i]).max(1) > 0)[0].tolist(), v=[un(v) for v in B[i][np.abs(B[i]).max(1) > 0]]) for i, f in enumerate(z['formas'])]

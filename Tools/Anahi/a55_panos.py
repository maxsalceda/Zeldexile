"""a55: escolhe as esferas que ficam por dentro da camisa e seguram o cabelo ("panos" em anahi_rig.json, lidas por HairCloth.cs).
A camisa acompanha vários ossos e as formas corretivas a movem centímetros quando os braços sobem: nenhuma cápsula presa a um osso fica sob ela.
Cada esfera encosta por dentro em um vértice da camisa e anda com ele. Aqui se escolhem os vértices e os raios, sobre poses tiradas do próprio jogo:
primeiro as da frente e dos ombros, onde as mechas pousam, depois as postas à mão, as das costas, onde o cabelo solto cai rente, e por fim as da barra de
trás, onde as pontas dele pousam.

  python Tools/Anahi/a55_panos.py          escolhe e compara com Tools/Anahi/panos.json
  python Tools/Anahi/a55_panos.py grava    escolhe e grava panos.json; depois: bash Tools/Anahi/refaz.sh exporta

As poses estão em Builds/anahi/panos/pano1..4.bin (1: planar, nadar, pulo e escalar, sem o planador aberto; 2: golpes, correr, andar, agachar e rolar;
3: planar com ele aberto; 4: escalar). Se a camisa, os
pesos ou as formas corretivas mudarem, tire-as de novo com a55_extrai.cs (o arquivo diz como)."""
import sys, json, os, struct, time
import numpy as np
RAIZ = 'D:/19 - Zeldexile'; AQUI = RAIZ + '/Tools/Anahi/panos.json'; t0 = time.time()
def diz(*a): print('[a55]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
def le(p):
    b = open(p, 'rb').read(); nv, nt, nb = struct.unpack_from('<3i', b, 0); o = 12; nomes = []
    for _ in range(nb): n = b[o]; nomes.append(b[o + 1:o + 1 + n].decode()); o += 1 + n
    def f(n, t='<f4'):
        nonlocal o
        a = np.frombuffer(b, t, n, o); o += 4 * n; return a
    v = f(nv * 3).reshape(-1, 3); n = f(nv * 3).reshape(-1, 3); w = np.frombuffer(b, np.dtype([('i', '<i4', 4), ('w', '<f4', 4)]), nv, o); o += 32 * nv
    t = f(nt, '<i4').reshape(-1, 3); bp = f(nb * 16).reshape(-1, 4, 4).transpose(0, 2, 1); P = []; B = []
    while o + 4 * (nb * 16 + nv * 3) <= len(b): P.append(f(nb * 16).reshape(-1, 4, 4).transpose(0, 2, 1)); B.append(f(nv * 3).reshape(-1, 3))
    return dict(v=v, n=n, i=w['i'], w=w['w'], t=t, bp=bp, nomes=nomes, P=np.array(P), B=np.array(B))
# ================= poses: a de repouso e uma amostra das do jogo, com o voo mais bem servido
A_ = [le(RAIZ + '/Builds/anahi/panos/pano%d.bin' % k) for k in (1, 2, 3, 4)]; d = A_[0]; N = d['nomes']
P = np.concatenate([a['P'] for a in A_]).astype(float); B = np.concatenate([a['B'] for a in A_]).astype(float)
T = np.array([[1, 0, 0, 0], [0, 0, 1, 0], [0, -1, 0, 0], [0, 0, 0, 1.]])   # da malha importada para a raiz do herói
Pr = T @ np.linalg.inv(d['bp'].astype(float)); Br = (np.c_[d['v'], np.ones(len(d['v']))] @ T.T)[:, :3]
q = [len(a['P']) for a in A_]; k = q[0] + q[1]; sel = np.r_[0:k:5, k:k + q[2]:2, k + q[2]:sum(q):3]
P = np.concatenate([Pr[None], P[sel]]); B = np.concatenate([Br[None], B[sel]]); poses = len(P)
# a malha tem vértices repetidos nas costuras da textura
n0 = (np.c_[d['n'], np.zeros(len(d['n']))] @ T.T)[:, :3]
_, ini, inv = np.unique(np.c_[np.round(Br * 1e5), np.round(n0 * 1.2)].astype(int), axis=0, return_index=True, return_inverse=True)
tri = inv.ravel()[d['t']]; B = B[:, ini]; W = d['w'][ini]; I = d['i'][ini]; Br = B[0]; nv = len(ini); nm = d['n'][ini].astype(float); Mb = P @ d['bp'].astype(float)
f = np.cross(Br[tri[:, 1]] - Br[tri[:, 0]], Br[tri[:, 2]] - Br[tri[:, 0]]); Nr = np.zeros_like(Br)
for j in range(3): np.add.at(Nr, tri[:, j], f)
Nr /= np.maximum(np.linalg.norm(Nr, axis=1, keepdims=True), 1e-12); cinta = (Br[:, 1] > 1.1) & (Br[:, 1] < 1.2)
if (Br[cinta, 0] * Nr[cinta, 0] + (Br[cinta, 2] - .02) * Nr[cinta, 2]).mean() < 0: Nr = -Nr
def fora(v):
    """Para onde o vértice v olha em cada pose, como HairCloth.Follow calcula: só pelos ossos."""
    n = np.einsum('k,pkij,j->pi', W[v], Mb[:, I[v]][..., :3, :3], nm[v]); return n / np.linalg.norm(n, axis=1, keepdims=True)
def folga(K, R, V): return np.linalg.norm(V - K[:, None], axis=2) - R   # quanto o pano fica por fora da esfera; negativo: ela o fura
def fps(idx, n):
    s = [idx[0]]; dd = np.linalg.norm(Br[idx] - Br[s[0]], axis=1)
    while len(s) < n: j = dd.argmax(); s.append(idx[j]); dd = np.minimum(dd, np.linalg.norm(Br[idx] - Br[idx[j]], axis=1))
    return np.array(s)
# ================= candidatas: no tronco e na frente do ombro; atrás, nada que siga o braço (brigaria com a cápsula dele e a mecha tremeria)
braco = (W * np.isin(I, [i for i, n in enumerate(N) if 'Arm' in n or 'Elbow' in n])).sum(1)
reg = np.where((braco < np.where(Br[:, 2] > .0, .6, .12)) & (Br[:, 1] > 1.02))[0]
U = fps(reg, 900); C = fps(reg, 420); todos = fps(np.arange(nv), 2600); BT = B[:, todos]; BU = B[:, U]; boas = []; cob = []
for v in C:
    n = fora(v)
    for R in (.02, .03, .045, .065, .09):
        if np.linalg.norm(Br[todos] - (Br[v] - Nr[v] * R), axis=1).min() < R - .004: continue
        K = B[:, v] - n * R; s = folga(K, R, BT).min(1)
        if np.percentile(s, 4) < -.007 or s.min() < -.014 or s[0] < -.004: continue
        boas.append((v, R, K)); cob.append(folga(K, R, BU) < .0055)
cob = np.array(cob); diz('candidatas', len(boas))
# ================= o que as cápsulas dos ossos já seguram
rig = json.load(open(os.environ.get('ANAHI_JOGO', RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned') + '/anahi_rig.json', encoding='utf-8-sig'))
def capsulas(V):
    """Quanto cada ponto do pano fica por fora das cápsulas dos ossos, em cada pose."""
    m = np.full(V.shape[:2], 9.)
    for c in rig['colisores']:
        if c['osso'] == 'Head': continue
        b = N.index(c['osso']); volta = np.linalg.inv(Pr[b]); a_, b_ = [np.einsum('pij,j->pi', P[:, b, :3, :], volta @ np.r_[c[z], 1]) for z in 'ab']
        s = b_ - a_; r = V - a_[:, None]; t = np.clip((r * s[:, None]).sum(2) / np.maximum((s * s).sum(1), 1e-9)[:, None], 0, 1)
        g = np.linalg.norm(r - t[..., None] * s[:, None], axis=2) - (c['raio_a'] + (c['raio_b'] - c['raio_a']) * t); m = np.minimum(m, np.where(g > -.03, g, 9.))
    return m
melhor = capsulas(BU); feito = melhor < .0055
# ================= escolha: a cada vez, a que mais cobre do que falta. Vale mais a frente, onde as mechas pousam, e o voo
u = Br[U]; axila = (abs(u[:, 0]) > .105) & (abs(u[:, 2]) < .07) & (u[:, 1] < 1.33); ombro = (u[:, 2] > 0) & (u[:, 1] > 1.2) & (abs(u[:, 0]) > .05); axila &= ~ombro
vale = np.where((u[:, 2] > .03) & (u[:, 1] > 1.1) & (abs(u[:, 0]) > .03), 3., 1.); vale = np.where(axila, .1, np.where(ombro, 3., vale)); vale = np.where(u[:, 1] > 1.415, .1, vale)
alto = lambda n: P[:, N.index(n), 1, 3]; voo = (alto('LeftForeArm') > alto('LeftArm') + .08) & (alto('RightForeArm') > alto('RightArm') + .08); pesa = np.where(voo, 3., 1.)[:, None]; sai = []
for _ in range(48):
    j = ((cob & ~feito) * vale * pesa).sum((1, 2)).argmax(); v, R, K = boas[j]; feito |= cob[j]; melhor = np.minimum(melhor, folga(K, R, BU)); sai.append((v, R))
# à mão, onde as fotos do voo ainda mostravam a mecha sumindo na frente do ombro: a maior esfera que couber junto de cada ponto
# Os pontos foram marcados numa camisa mais folgada. Com ela ajustada ao corpo o pano fica até 18 mm para dentro deles: valem os vértices em volta do mais próximo
def junto(w): d_ = np.linalg.norm(Br - w, axis=1); return np.where(d_ < max(.013, d_.min() + .006))[0]
for w in ((.107, 1.332, .061), (.098, 1.3, .087), (.095, 1.358, .052), (-.1, 1.297, .089), (-.092, 1.355, .052)):
    perto = [(-R, np.linalg.norm(Br[v] - w), v) for v, R, _ in boas if R <= .045 and np.linalg.norm(Br[v] - w) < .017]
    if perto and not any(np.linalg.norm(Br[o] - Br[min(perto)[2]]) < .008 for o, _ in sai): sai.append((min(perto)[2], -min(perto)[0]))
for w in ((.12, 1.272, .094), (.136, 1.236, .099), (.133, 1.206, .115), (.119, 1.169, .10), (.116, 1.291, .073), (-.124, 1.27, .09), (-.143, 1.22, .097), (-.137, 1.207, .117), (-.134, 1.188, .105), (-.119, 1.2, .147), (-.123, 1.327, .057), (.145, 1.354, .04)):
    op = []
    for v in junto(w):
        n = fora(v)
        for R in (.012, .016, .02, .03):
            s = folga(B[:, v] - n * R, R, BT).min(1); p4 = np.percentile(s, 4)
            if p4 > -.0045 and s.min() > -.010: op.append((R, p4, v))
    if op: sai.append((max(op)[2], max(op)[0]))
    else: diz('nada cabe em', w)
# sob a axila e na barra da manga esquerda: ao sacar a segunda espada o braço cruza o peito, volta, e a mecha da frente cai ali. Do lado direito as
# mesmas esferas puseram a mecha dentro do corpo num golpe (18,6 mm, -zxcabelo), por isso não estão
for w in ((-.134, 1.171, .0), (-.140, 1.179, .034), (-.142, 1.184, .05), (-.140, 1.205, .042), (-.153, 1.213, .045), (-.174, 1.225, .046), (-.187, 1.228, .042), (-.163, 1.231, .049), (-.171, 1.262, .047), (-.197, 1.182, .035), (-.163, 1.17, .02), (-.178, 1.176, .034), (-.194, 1.221, .04)):
    op = []
    for v in junto(w):
        n = fora(v)
        for R in (.012, .016, .02, .03, .045):
            s = folga(B[:, v] - n * R, R, BT).min(1); p4 = np.percentile(s, 4)
            if p4 > -.0045 and s.min() > -.010: op.append((R, p4, v))
    if op and not any(np.linalg.norm(Br[o] - Br[max(op)[2]]) < .008 for o, _ in sai): sai.append((max(op)[2], max(op)[0]))
    elif not op: diz('nada cabe em', w)
# ================= as costas. O cabelo cai rente a elas, e é ali que ele pousa quando o tronco torce (a aterrissagem do pulo, o fim do golpe pesado). As cápsulas
# do tronco são quase esferas e deixavam o pano até 2 cm por fora delas na lombar e nos flancos: a mecha afundava na camisa (17 mm, -zxcabelo). Só entram esferas
# que olham para trás, porque as cadeias das costas não encostam nas outras (HairSim.Meets). Antes, a conta do que as esferas postas à mão já seguram.
for v, R in sai: melhor = np.minimum(melhor, folga(B[:, v] - fora(v) * R, R, BU))
feito = melhor < .0055; lombar = (u[:, 2] < -.02) & (u[:, 1] > 1.04) & (u[:, 1] < 1.345) & (abs(u[:, 0]) < .135); pode = np.array([Nr[v][2] < -.55 for v, _, _ in boas]); tras = 0
while tras < 20:
    ganho = np.where(pode, ((cob & ~feito) * lombar).sum((1, 2)), -1); j = int(ganho.argmax())
    if ganho[j] <= 0: break
    v, R, K = boas[j]; pode[j] = False
    if any(np.linalg.norm(Br[o] - Br[v]) < .008 for o, _ in sai): continue
    feito |= cob[j]; melhor = np.minimum(melhor, folga(K, R, BU)); sai.append((v, R)); tras += 1
# ================= a barra de trás. Ela é fofa sobre o cós e fica 6 a 8 mm para fora das cápsulas do quadril; as pontas do cabelo pousam ali ao andar e sumiam
# atrás dela (uma faixa de pano cruzando as pontas, vista de costas). Abaixo de 1,02 de altura nenhuma das passadas acima olha: esta tem alvos e candidatas próprios.
barra = np.where((Br[:, 2] < -.02) & (Br[:, 1] < 1.045) & (abs(Br[:, 0]) < .14))[0]; BB = B[:, fps(barra, min(220, len(barra)))]; mb = capsulas(BB); cand = []; nb = 0
for v, R in sai: mb = np.minimum(mb, folga(B[:, v] - fora(v) * R, R, BB))
antes_b = np.percentile(mb, [99, 100]) * 1e3; olha_tras = barra[Nr[barra][:, 2] < -.55]
for v in fps(olha_tras, min(160, len(olha_tras))):
    n = fora(v)
    for R in (.012, .016, .02, .03, .045):
        if np.linalg.norm(Br[todos] - (Br[v] - Nr[v] * R), axis=1).min() < R - .004: continue
        K = B[:, v] - n * R; s = folga(K, R, BT).min(1)
        if np.percentile(s, 4) < -.007 or s.min() < -.014 or s[0] < -.004: continue
        cand.append((v, R, folga(K, R, BB)))
while nb < 8 and cand:
    falta = mb > .0025; ganho = [(falta & (f < .0025)).sum() for _, _, f in cand]; j = int(np.argmax(ganho)); v, R, f = cand.pop(j)
    if ganho[j] < .002 * falta.size: break
    if any(np.linalg.norm(Br[o] - Br[v]) < .008 for o, _ in sai): continue
    mb = np.minimum(mb, f); sai.append((v, R)); nb += 1
panos = [dict(v=[round(float(x), 5) for x in Br[v]], raio=round(float(R), 4)) for v, R in sai]
# postas à mão para a parada de 29/12/2026, que levanta o ombro esquerdo: entre 1,29 e 1,36 m a camisa sobrava 12 mm além de tudo e a mecha da frente sumia nela.
# A pose não está nos pano*.bin. Hoje a escolha acima dá outras esferas que as de panos.json (a camisa mudou depois): estas três foram só somadas ao arquivo
panos += [dict(v=v, raio=r) for v, r in (([-.10794, 1.35119, .04368], .02), ([-.08905, 1.33961, .05539], .03), ([-.09036, 1.32574, .06068], .02))]
diz(len(panos), 'esferas (%d nas costas, %d na barra); camisa além delas, na frente: p90 %.0f mm, p99 %.0f mm; nas costas: p90 %.0f mm, p99 %.0f mm, o pior %.0f mm' % ((tras, nb) + tuple(np.percentile(melhor[:, u[:, 2] > .03], [90, 99]) * 1e3) + tuple(np.percentile(melhor[:, lombar], [90, 99, 100]) * 1e3)))
diz('barra de trás: o pano ficava até %.0f mm além das cápsulas (p99 %.0f mm); com as esferas, %.0f mm (p99 %.0f mm)' % (antes_b[1], antes_b[0], *np.percentile(mb, [100, 99]) * 1e3))
try: antes = json.load(open(AQUI, encoding='utf-8'))['panos']
except FileNotFoundError: antes = []
iguais = len(antes) == len(panos) and all(a['raio'] == b['raio'] and np.allclose(a['v'], b['v'], atol=2e-4) for a, b in zip(antes, panos)); diz('igual a panos.json' if iguais else 'DIFERENTE de panos.json (%d esferas lá)' % len(antes))
if 'grava' in sys.argv[1:]: json.dump(dict(panos=panos), open(AQUI, 'w', encoding='utf-8', newline='\n'), indent=1); diz('gravado')

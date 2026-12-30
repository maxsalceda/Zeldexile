"""Mãos que seguram: duas formas, pegaD e pegaE, que enrolam os quatro dedos em volta de um cabo e trazem o polegar por cima.
Acha sozinho o polegar, as juntas e o lado da palma, pela própria malha. Chamado por mor_corpo.py."""
import numpy as np


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def grupos(viz, dentro):
    """Pedaços ligados dos vértices marcados."""
    falta = set(np.where(dentro)[0]); L = []
    while falta:
        pilha = [falta.pop()]; g = []
        while pilha:
            i = pilha.pop(); g.append(i)
            for j in viz[i]:
                if j in falta: falta.remove(j); pilha.append(j)
        L.append(np.array(g))
    return sorted(L, key=len, reverse=True)


def mao(o, ro, osso, direita, P, viz):
    vg = o.vertex_groups[osso].index; w = np.array([max([g.weight for g in v.groups if g.group == vg] or [0]) for v in o.data.vertices])
    M = w > .5; b0 = np.array(ro.data.bones[osso].head_local); ante = np.array(ro.data.bones[osso.replace('Hand', 'ForeArm')].head_local); f = b0 - ante; f /= np.linalg.norm(f)
    for _ in range(3):        # o eixo vai da junta do pulso ao meio das pontas dos dedos
        u = (P - b0) @ f; alto = u[M].max(); pontas = P[M & (u > alto * .80)].mean(0); f = pontas - b0; f /= np.linalg.norm(f)
    u = (P - b0) @ f; fim = u[M].max(); melhor = None
    for c in np.arange(fim * .80, fim * .30, -fim * .012):          # os quatro dedos, do corte mais alto ao mais baixo em que ainda são quatro
        G = [g for g in grupos(viz, M & (u > c)) if len(g) >= 8 and u[g].max() > fim * .62]
        if len(G) >= 4: melhor = sorted(G, key=lambda g: -u[g].max())[:4]; ud = c
        elif melhor is not None: break
    if melhor is None: raise RuntimeError('sem dedos: ' + osso)
    dedos = np.zeros(len(P), bool); dedos[np.concatenate(melhor)] = True
    c0 = P[M & ~dedos & (u > fim * .22) & (u < ud)].mean(0); R0 = P - c0
    # a linha dos nós dá o lado: o mindinho, o mais curto das duas pontas, fica do lado contrário ao polegar
    raiz = [P[g][u[g] < u[g].min() + fim * .06].mean(0) for g in melhor]; s = np.linalg.svd(np.array(raiz) - np.mean(raiz, 0))[2][0]; s -= f * (s @ f); s /= np.linalg.norm(s)
    fila = sorted(melhor, key=lambda g: (P[g] @ s).mean()); s = s if u[fila[0]].max() < u[fila[-1]].max() else -s
    n = np.cross(s, f) if direita else np.cross(f, s); S = (P - b0) @ s; H = (P - b0) @ n
    it = int(np.argmax(np.where(M & ~dedos & (u > fim * .32) & (u < fim * .85), R0 @ (s + n * .55 + f * .25), -9)))
    v = P[it] - c0; v -= f * (v @ f) * .5; v /= np.linalg.norm(v); w1 = R0 @ v; ded = None          # a ponta do polegar é a mais afastada; cresce dela até a palma
    for c in np.arange(w1[it] * .9, 0, -fim * .008):
        g = next(g for g in grupos(viz, M & ~dedos & (w1 > c) & (u > fim * .08)) if it in g); q = P[g] - P[g].mean(0); e = np.linalg.svd(q, full_matrices=False)[2]
        if ded is not None and np.ptp(q @ e[1]) > fim * .21: break
        ded = g
    pol = np.zeros(len(P), bool); pol[ded] = True; uc = u[ded].min()
    ini = ud - fim * .055; L = fim - ini; r = L / 3.75; cen = []; hm = []; sm = []
    for g in melhor: hm.append(np.polyfit(u[g], H[g], 2)); k = np.polyfit(u[g], S[g], 1); sm.append(k); cen.append(np.polyval(k, ini))        # a linha do meio de cada dedo
    cen = np.array(cen); larg = np.ptp(cen) / max(len(cen) - 1, 1); Q = P.copy(); D = np.zeros_like(P)
    alvo = M & ~pol & (u > ini - fim * .04); i = np.where(alvo)[0]; W = np.exp(-((S[i, None] - cen[None]) / (larg * .38)) ** 2) + 1e-9
    for j, g in enumerate(melhor): W[np.isin(i, g)] = 0; W[np.isin(i, g), j] = 1
    W /= W.sum(1)[:, None]; ui = u[i]; q = np.maximum(ui, ini); meio = sum(W[:, j] * np.polyval(hm[j], q) for j in range(len(hm))); m0 = sum(W[:, j] * np.polyval(hm[j], ini) for j in range(len(hm)))
    d = np.maximum(ui - ini, 0); a = d / r; mx = 3.55; ae = np.minimum(a, mx); sobra = (a - ae) * r; h = (H[i] - meio); rr = r - h
    nu = ini + rr * np.sin(ae) + sobra * np.cos(ae); nh = m0 + r - rr * np.cos(ae) + sobra * np.sin(ae); peso = suave(-fim * .04, fim * .01, ui - ini)
    lado = sum(W[:, j] * (np.polyval(sm[j], ini) - np.polyval(sm[j], q)) for j in range(len(sm)))        # e cada dedo se endireita: enrolam lado a lado
    D[i] = ((nu - ui) * peso)[:, None] * f + ((nh - H[i]) * peso)[:, None] * n + (lado * peso)[:, None] * s
    # polegar: dobra na base e deita por cima dos dedos fechados
    t = P[pol]; ponta = P[it]; af = np.linalg.norm(t - ponta, axis=1); pe = t[af > af.max() * .82].mean(0); v0 = ponta - pe; comp = np.linalg.norm(v0); v0 /= comp
    dois = np.sort(cen)[-2:].mean(); v1 = b0 + f * (ini + r * .35) + n * (np.mean([np.polyval(k, ini) for k in hm]) + 2 * r + fim * .05) + s * dois - pe; v1 /= np.linalg.norm(v1); ei = np.cross(v0, v1); sn = np.linalg.norm(ei); ang = min(np.arctan2(sn, v0 @ v1), 1.35); ei /= sn + 1e-9
    j = np.where(M & (pol | ((np.linalg.norm(P - pe, axis=1) < comp * .45) & (S > S[pol].mean() - comp * .8) & (u < ini) & ~dedos)))[0]; x = (P[j] - pe) @ v0; an = ang * suave(-.18, .62, x / comp) * np.where(pol[j], 1, .6); R = P[j] - pe
    rod = R * np.cos(an)[:, None] + np.cross(ei, R) * np.sin(an)[:, None] + ei * (R @ ei)[:, None] * (1 - np.cos(an))[:, None]; D[j] += rod - R
    # onde passa o cabo: o meio do rolo dos dedos, ao longo da linha dos nós
    eixo = b0 + f * ini + n * (float(np.mean([np.polyval(k, ini) for k in hm])) + r) + s * float(cen.mean())
    print('[mao]', o.name, osso, 'f', f.round(2), 's', s.round(2), 'n', n.round(2), 'polegar', len(ded), 'corte mm', round(uc * 1000), 'dedos', [(len(g), round(u[g].max() * 1000), round(S[g].mean() * 1000)) for g in melhor], 'dedos', len(melhor), 'compr mm', round(fim * 1000), 'raio mm', round(r * 1000, 1), 'polegar graus', round(float(np.degrees(ang))))
    # para o esqueleto dos dedos (mor_esqueleto.py): a linha de cada dedo, do mindinho ao indicador, e a do polegar
    ordem = sorted(range(len(melhor)), key=lambda k: (P[melhor[k]] @ s).mean()); linha = lambda k: (lambda q: b0 + f * q + s * np.polyval(sm[k], q) + n * np.polyval(hm[k], np.clip(q, ini, u[melhor[k]].max() - fim * .04)))
    ossos = dict(f=f, s=s, n=n, b0=b0, u=u, S=S, H=H, corte=ud, fim=fim, dedos=[dict(v=melhor[k], linha=linha(k), ponta=float(u[melhor[k]].max()), meio=float(cen[k])) for k in ordem], larg=larg,
                 polegar=dict(v=ded, base=pe, ponta=ponta, eixo=ei, dir=v0), grosso=float(np.median([np.std(H[g] - np.polyval(hm[k], u[g])) for k, g in enumerate(melhor)]) * 1.35))
    return D, dict(cabo=eixo, ao_longo=s, frente=f, palma=n, raio=r, ossos=ossos)


def segura(o, ro, formas=True):
    """Acrescenta as duas formas (se pedidas) e devolve, por mão, onde o cabo passa e onde ficam os dedos."""
    base = o.data.shape_keys.key_blocks['base'].data; P = np.array([v.co[:] for v in base]); viz = [[] for _ in P]
    for a in o.data.edges: i, j = a.vertices; viz[i].append(j); viz[j].append(i)
    R = {}
    for osso, nome, direita in (('RightHand', 'pegaD', True), ('LeftHand', 'pegaE', False)):
        D, R[nome] = mao(o, ro, osso, direita, P, viz)
        if not formas: continue
        k = o.shape_key_add(name=nome); k.data.foreach_set('co', (P + D).astype(np.float32).ravel())
    return R

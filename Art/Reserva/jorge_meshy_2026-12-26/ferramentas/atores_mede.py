"""Mede as capturas de -zxatores: objeto e corpo se atravessam? o movimento é de gente ou de boneco?
Lê os a-malha-<id>-NN.bin (pele e objetos já na pose, no eixo da pessoa) e os CSV dos ossos (ActorsCapture.cs), e do modelo
do jogo (<id>.fbx, <id>_mao.json e <id>_rig.json; se a pasta tiver uma cópia deles em modelos/, dela) tira os pesos da
pele, a pose de repouso, onde o punho fecha e onde fica a boca. Só numpy.
Uso: python atores_mede.py <pasta> [ids separados por espaço ou vírgula]      (sai com código 1 se algo falhar)

Como se mede:
 1 atravessa   amostras a cada 6 mm no objeto contra a pele inteira, e vértices da pele contra o objeto. Dentro = número de voltas
               (ângulo sólido) >= 0,5: aguenta malha aberta e camadas. Profundidade = distância à superfície mais próxima. Não
               conta a mão que segura (pele de mão e antebraço a menos de 11 cm do punho) nem, no cachimbo e no pirulito, a boca.
 2 membro      vértices de mão e antebraço dentro do resto da pele sem os braços (tronco, coxas, cabeça; roupa e cabelo contam),
               fora os que já nascem dentro no repouso.
 3 juntas      cotovelo e joelho com sinal (negativo = dobrou ao contrário), punho em flexão e desvio (+ para o polegar),
               giro da cabeça sobre o peito, comprimento dos ossos.
 4 suavidade   velocidade e aceleração de cada junta; estalo = aceleração alta e sozinha num quadro; parado = o osso não gira nem
               anda por mais de 1 s. A parada do martelo na bigorna é batida de verdade e não conta.
               Tranco = o quadril ou a cabeça anda num quadro muito mais que nos dois de antes e nos dois de depois.
 5 pé          quanto o pé anda no chão durante cada apoio (ponta baixa e sem subir nem descer), medido na ponta e no tornozelo:
               vale o que menos andou, para girar sobre a ponta não contar. Em marcha = andando reto;
               partir e chegar = virar, levantar, assentar.
               Lâmina = nos a-passo-*.bin, quanto da espada nas costas, abaixo da guarda, está dentro da perna de quem anda.
 6 laço        menor período em que a pose do tronco volta a ser a mesma, e quanto o tronco balança."""
import csv, glob, json, os, re, struct, sys, zlib
from multiprocessing import Pool
import numpy as np

# ---------------------------------------------------------------- limites
OBJETO_MM, MINIMO = 8., 3            # objeto x pele: profundidade tolerada e quantas amostras valem um contato
MEMBRO_MM = 12.                      # mão ou antebraço no corpo: carne e pano cedem um pouco
MAO_M, BOCA_M = .11, .045            # raio que se desconta em volta do punho que segura e da boca (cachimbo e pirulito)
COTOVELO = JOELHO = (-5., 150.)      # graus; menos que zero é ao contrário
PULSO_FLEXAO, PULSO_DESVIO, PESCOCO = 75., 35., 70.
OSSO_PARTE, OSSO_MM = .01, 3.         # um osso muda de comprimento se passar dos dois: parte dele mesmo e milímetros
VELOCIDADE, ACELERACAO = 1000., 40000.      # graus/s e graus/s2 em qualquer junta
ESTALO, ESTALO_PERNA, ESTALO_VEZES = 6000., 15000., 5.      # um estalo passa disto (1,7 grau num quadro; 4,2 na perna que anda, que bate no chão) e de tantas vezes a vizinhança
PARADO_S, PARADO_GRAUS, PARADO_MM = 1., .10, .3      # osso parado: em 1 s não gira nem anda mais que isto
PARADO_PARTE = .05                   # parte do tempo que um osso (fora pernas e pés) pode ficar assim
PE_APOIO_CM, PE_PARADO_CM = 3., 2.   # escorregão tolerado por passo ao andar, e no posto, sem sair do lugar
LACO_S, BALANCO = 8., (1.5, 40.)     # o tronco não pode se repetir antes disto; amplitude do balanço, em graus
TRANCO_MM, TRANCO_VEZES = 3.5, 1.9    # o corpo inteiro anda de repente num quadro: passa disto e de tantas vezes o quadro vizinho que mais andou
LAMINA_MM = 35.                      # quanto da perna ou do pano dela pode entrar na lâmina de quem anda com a espada nas costas
QUADROS = 60
AQUI = os.path.dirname(os.path.abspath(__file__))
MODELOS = os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned', 'Moradores')

OSSO = dict(Hips='Hips', Spine='Spine02', Chest='Spine01', UpperChest='Spine', Neck='neck', Head='Head')
PAI = dict(Spine='Hips', Chest='Spine', Neck='Chest', Head='Neck')
FALA = dict(Hips='quadril', Spine='barriga', Chest='peito', UpperChest='peito alto', Neck='pescoço', Head='cabeça')
for l, s in (('Left', 'E'), ('Right', 'D')):
    OSSO.update({l + a: l + b for a, b in dict(Shoulder='Shoulder', UpperArm='Arm', LowerArm='ForeArm', Hand='Hand', UpperLeg='UpLeg', LowerLeg='Leg', Foot='Foot', Toes='ToeBase').items()})
    PAI.update({l + a: b if b in OSSO else l + b for a, b in dict(Shoulder='Chest', UpperArm='Shoulder', LowerArm='UpperArm', Hand='LowerArm', UpperLeg='Hips', LowerLeg='UpperLeg', Foot='LowerLeg', Toes='Foot').items()})
    FALA.update({l + a: b + ' ' + s for a, b in dict(Shoulder='ombro', UpperArm='braço', LowerArm='antebraço', Hand='mão', UpperLeg='coxa', LowerLeg='canela', Foot='pé', Toes='dedos').items()})
NOMES = list(OSSO); IDX = {b: i for i, b in enumerate(NOMES)}
COISA = dict(Ladle='concha', Pipe='cachimbo', Fan='leque', Hammer='martelo', Tongs='tenaz', Greatsword='espada', Lollipop='pirulito')


# ---------------------------------------------------------------- arquivos
def le_fbx(f):
    """FBX binário -> lista de (nome, propriedades, filhos)."""
    b = open(f, 'rb').read(); F, H = ('<QQQB', 25) if struct.unpack_from('<I', b, 23)[0] >= 7500 else ('<IIIB', 13)

    def no(i):
        fim, n, _, ln = struct.unpack_from(F, b, i); i += H
        if not fim: return None, i
        nome = b[i:i + ln].decode(); i += ln; P = []; L = []
        for _ in range(n):
            t = chr(b[i]); i += 1
            if t in 'YCIFDL': c = dict(Y='h', C='?', I='i', F='f', D='d', L='q')[t]; P.append(struct.unpack_from('<' + c, b, i)[0]); i += struct.calcsize(c)
            elif t in 'SR': k = struct.unpack_from('<I', b, i)[0]; P.append(b[i + 4:i + 4 + k]); i += 4 + k
            else: k, e, c = struct.unpack_from('<III', b, i); i += 12; d = b[i:i + c]; i += c; P.append(np.frombuffer(zlib.decompress(d) if e else d, dict(f='<f4', d='<f8', l='<i8', i='<i4', b='i1')[t], k))
        while i < fim:
            k, i = no(i)
            if k is None: break
            L.append(k)
        return (nome, P, L), fim
    i = 27; R = []
    while True:
        k, i = no(i)
        if k is None: return R
        R.append(k)


def le_bin(f):
    """[(nome, vértices, uv, triângulos)]: primeiro o corpo, depois cada objeto."""
    b = open(f, 'rb').read(); i = 0; R = []
    while True:
        n = s = 0
        while True:
            c = b[i]; i += 1; n |= (c & 127) << s; s += 7
            if c < 128: break
        nome = b[i:i + n].decode(); i += n
        if not nome: return R
        nv, nt = struct.unpack_from('<ii', b, i); i += 8
        v = np.frombuffer(b, '<f4', nv * 3, i).reshape(-1, 3).astype(float); i += nv * 12
        u = np.frombuffer(b, '<f4', nv * 2, i).reshape(-1, 2).astype(float); i += nv * 8
        t = np.frombuffer(b, '<i4', nt, i).reshape(-1, 3); i += nt * 4; R.append((nome, v, u, t))


def le_csv(f):
    L = list(csv.reader(open(f, encoding='utf-8'))); h = L[0]; A = [a for a in L[1:] if len(a) == len(h)]; M = np.array([[float(x) for x in a[next(i for i, k in enumerate(h) if k.endswith('.px')):]] for a in A]).reshape(len(A), -1, 7); Q = M[:, :, 3:]
    return dict(I={x[:-3]: i for i, x in enumerate(h[next(i for i, k in enumerate(h) if k.endswith('.px'))::7])}, P=M[:, :, :3], Q=Q / np.linalg.norm(Q, axis=2, keepdims=True), pe=np.array([[float(x) for x in a[3:7]] for a in A]), fase=np.array([a[1] for a in A]), clipe=np.array([a[2] for a in A]), aro=np.array([float(a[h.index('aro')]) for a in A]) if 'aro' in h else None)


def matriz(q):
    x, y, z, w = np.moveaxis(q, -1, 0)
    return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(q.shape[:-1] + (3, 3))


def vezes(a, b):
    """conj(a) * b: o giro que leva de a até b."""
    x, y, z, w = np.moveaxis(a * (-1, -1, -1, 1), -1, 0); X, Y, Z, W = np.moveaxis(b, -1, 0)
    return np.stack([w * X + x * W + y * Z - z * Y, w * Y - x * Z + y * W + z * X, w * Z + x * Y - y * X + z * W, w * W - x * X - y * Y - z * Z], -1)


def giro(q):
    """Vetor de giro em graus."""
    q = q * np.where(q[..., 3:] < 0, -1, 1); s = np.linalg.norm(q[..., :3], axis=-1, keepdims=True); return np.degrees(2 * np.arctan2(s, q[..., 3:])) * q[..., :3] / np.maximum(s, 1e-12)


uni = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


class Modelo:
    """O que o modelo do jogo sabe e a captura não diz: pesos, repouso, punho e boca (tudo no eixo do Unity, em metros)."""

    def __init__(self, pessoa, pasta):
        casa = os.path.join(pasta, 'modelos'); casa = casa if os.path.exists(os.path.join(casa, pessoa + '.fbx')) else MODELOS
        R = le_fbx(os.path.join(casa, pessoa + '.fbx')); ob = [k for n, _, F in R if n == 'Objects' for k in F]; con = [q[1] for n, _, F in R if n == 'Connections' for q in F]
        nome = lambda k: k[1][1].split(b'\0')[0].decode()
        g = next(k for k in ob if k[0] == 'Geometry' and nome(k) == pessoa and k[1][2] == b'Mesh'); f = {x[0]: x for x in reversed(g[2])}
        V = f['Vertices'][1][0].reshape(-1, 3); self.V = np.stack([-V[:, 0], V[:, 2], -V[:, 1]], 1); p = f['PolygonVertexIndex'][1][0]; self.canto = np.where(p < 0, -p - 1, p)
        u = {x[0]: x[1][0] for x in f['LayerElementUV'][2] if x[1]}; self.uv = u['UV'].reshape(-1, 2)[u['UVIndex']]
        pele = [a[1] for a in con if a[2] == g[1][0]]; pele = {a[1] for a in con if a[2] in pele}; S = np.diag([-1., 1, 1]); self.W = np.zeros((len(V), len(NOMES))); self.puro = np.zeros(len(V)); self.at = {}; self.rot = {}; volta = {b: a for a, b in OSSO.items()}
        # osso de ajuda (torção, meia-junta, dedo) conta como o osso de que ele nasce; a meia-junta, como o de cima (a do quadril, como a coxa)
        m = os.path.join(casa, pessoa + '_rig.json'); meia = {x['osso']: x['filho' if 'quadril' in x['osso'] else 'pai'] for x in json.load(open(m)).get('meias', [])} if os.path.exists(m) else {}
        osso = {k[1][0]: nome(k) for k in ob if k[0] == 'Model'}; pai = {osso[a[1]]: osso[a[2]] for a in con if a[1] in osso and a[2] in osso}

        def dono(n):
            while n and n not in volta: n = meia.get(n) or pai.get(n)
            return volta.get(n)
        for k in ob:
            if k[0] != 'Deformer' or k[1][0] not in pele or k[1][2] != b'Cluster' or not dono(nome(k)): continue
            d = {x[0]: x[1][0] for x in k[2]}; b = dono(nome(k)); M = d['TransformLink'].reshape(4, 4).T; proprio = nome(k) in volta
            if 'Indexes' in d:
                self.W[d['Indexes'], IDX[b]] += d['Weights']
                if proprio: self.puro[d['Indexes']] = np.maximum(self.puro[d['Indexes']], d['Weights'])
            if not proprio: continue
            self.at[b] = S @ M[:3, 3]; self.rot[b] = S @ uni(M[:3, :3].T).T @ S
        m = os.path.join(casa, pessoa + '_mao.json'); self.mao = json.load(open(m)) if os.path.exists(m) else {}
        self.boca = np.array(self.mao['boca']) if 'boca' in self.mao else None

    def eixos(self, lado):
        """Dedos, polegar e palma da mão em repouso."""
        g = self.mao.get('D' if lado == 'Right' else 'E')
        if g: return [uni(np.array(g[k])) for k in ('fingers', 'along', 'palm')]
        d = uni(self.at[lado + 'Hand'] - self.at[lado + 'LowerArm']); a = uni(np.array([0, 0, 1.]) - d * d[2]); return d, a, np.cross(a, d) * (1 if lado == 'Right' else -1)

    def veste(self, uv, quadro=None):
        """Casa a malha da captura com o modelo pelo UV. Cachos e lados espelhados podem dividir o mesmo texel."""
        ch = lambda a: map(tuple, np.round(a * 20000).astype(int).tolist())
        d, repetidos = {}, {}
        for k, i in zip(ch(self.uv), self.canto):
            primeiro = d.setdefault(k, i)
            if quadro is not None and primeiro != i:
                repetidos.setdefault(k, {primeiro}).add(i)
        lados = list(ch(uv))
        liga = np.array([d.get(k, -1) for k in lados])
        if not repetidos: return liga

        # Desempate só para pontos rígidos presos ao mesmo osso. Volta à pose de repouso uma vez
        # e mantém a correspondência nos demais quadros. O primeiro UV da rampa do cabelo do Jorge
        # podia estar do lado oposto da cabeça, a mais de 20 cm do ponto da captura.
        V, P, G, I = quadro
        dono = self.W.argmax(1)
        grupos = {}
        for k, ids in repetidos.items():
            ids = np.array(sorted(ids))
            b = NOMES[dono[ids[0]]]
            if b in I and b in self.at and np.all(dono[ids] == dono[ids[0]]) and np.all(self.puro[ids] > .999):
                grupos[k] = (b, ids)
        for j, k in enumerate(lados):
            if k not in grupos: continue
            b, ids = grupos[k]
            repouso = self.at[b] + self.rot[b] @ G[I[b]].T @ (V[j] - P[I[b]])
            liga[j] = ids[np.argmin(np.sum((self.V[ids] - repouso) ** 2, axis=1))]
        return liga


# ---------------------------------------------------------------- dentro e fora
def blocos(P, lado=.06):
    c, i = np.unique(np.floor(P / lado).astype(int), axis=0, return_inverse=True); i = i.ravel(); o = np.argsort(i, kind='stable'); return np.split(o, np.cumsum(np.bincount(i))[:-1])


class Solido:
    """Malha com número de voltas (perto, triângulo a triângulo; longe, um dipolo por bloco) e distância à superfície."""

    def __init__(self, V, T):
        self.t = V[T]; a, b, c = self.t.transpose(1, 0, 2); self.n = np.cross(b - a, c - a) / 2; self.c = (a + b + c) / 3; self.r = np.linalg.norm(self.t - self.c[:, None], axis=2).max(1)
        if len(T) and (self.n * (self.c - self.c.mean(0))).sum() < 0: self.n = -self.n; self.t = self.t[:, ::-1]
        self.b = blocos(self.c, .035) if len(T) else []; A = np.linalg.norm(self.n, axis=1) + 1e-12
        self.bc = np.array([(self.c[k] * A[k, None]).sum(0) / A[k].sum() for k in self.b]).reshape(-1, 3); self.bn = np.array([self.n[k].sum(0) for k in self.b]).reshape(-1, 3)
        self.br = np.array([(np.linalg.norm(self.c[k] - m, axis=1) + self.r[k]).max() for k, m in zip(self.b, self.bc)]); self.t4, self.bc4, self.bn4 = (x.astype(np.float32) for x in (self.t, self.bc, self.bn))

    def voltas(self, P):
        w = np.zeros(len(P))
        for k in blocos(P, .045) if len(P) and len(self.b) else []:
            p = P[k]; m = p.mean(0); rp = np.linalg.norm(p - m, axis=1).max(); dm = np.linalg.norm(self.bc - m, axis=1); toca = np.where(dm - self.br <= rp)[0]
            if not len(toca) or all((np.linalg.norm(self.c[self.b[i]] - m, axis=1) - self.r[self.b[i]] > rp).all() for i in toca): p = m[None]        # nenhuma parede no meio: todos do mesmo lado
            perto = dm < 2.2 * self.br + len(p[1:2]) * rp; p = p.astype(np.float32)
            d = self.bc4[~perto] - p[:, None]; w[k] = (np.einsum('ijk,jk->ij', d, self.bn4[~perto]) / np.einsum('ijk,ijk->ij', d, d) ** 1.5).sum(1)
            if perto.any():
                q = self.t4[np.concatenate([self.b[i] for i in np.where(perto)[0]])]; a, b, c = (q[:, i] - p[:, None] for i in range(3)); e = lambda x, y: np.einsum('ijk,ijk->ij', x, y); la, lb, lc = (np.sqrt(e(x, x)) for x in (a, b, c))
                x = b[..., [1, 2, 0]]; x *= c[..., [2, 0, 1]]; x -= b[..., [2, 0, 1]] * c[..., [1, 2, 0]]; w[k] += 2 * np.arctan2(e(a, x), la * lb * lc + e(a, b) * lc + e(b, c) * la + e(c, a) * lb).sum(1)
        return w / (4 * np.pi)

    def longe(self, P):
        """Distância à superfície e o triângulo mais próximo."""
        D = np.full(len(P), 9.); I = np.zeros(len(P), int)
        for k in blocos(P, .04) if len(P) else []:
            p = P[k]; m = p.mean(0); rp = np.linalg.norm(p - m, axis=1).max(); d = np.linalg.norm(self.c - m, axis=1); q = np.where(d - self.r - rp <= d.min() + rp)[0]
            a, b, c = self.t[q].transpose(1, 0, 2); x = p[:, None]; n = uni(self.n[q]); h = ((x - a) * n).sum(2); y = x - h[..., None] * n; s = 1 if ((np.cross(b - a, c - a) * n).sum(1) >= 0).all() else np.sign((np.cross(b - a, c - a) * n).sum(1))
            den = np.ones(h.shape, bool); e = np.full(h.shape, 9.)
            for u, v in ((a, b), (b, c), (c, a)):
                den &= (np.cross(v - u, y - u) * n).sum(2) * s >= 0; f = v - u; z = np.clip(((x - u) * f).sum(2) / np.maximum((f * f).sum(1), 1e-14), 0, 1); e = np.minimum(e, np.linalg.norm(x - u - z[..., None] * f, axis=2))
            e = np.where(den, np.abs(h), e); j = e.argmin(1); D[k] = e[np.arange(len(k)), j]; I[k] = q[j]
        return D, I


def espalha(V, T, passo=.006):
    """Amostras por igual na superfície: (triângulo, pesos), para reusar em todo quadro."""
    t = V[T]; L = np.linalg.norm(t - np.roll(t, 1, 1), axis=2).max(1); n = np.clip(np.ceil(L / passo), 1, 200).astype(int); I = []; B = []
    for k in np.unique(n):
        a, b = np.meshgrid(np.arange(k + 1), np.arange(k + 1)); m = a + b <= k; w = np.stack([a[m], b[m], k - a[m] - b[m]], 1) / k; q = np.where(n == k)[0]; I.append(np.repeat(q, len(w))); B.append(np.tile(w, (len(q), 1)))
    I = np.concatenate(I); B = np.concatenate(B); P = (t[I] * B[..., None]).sum(1); u = np.unique(np.floor(P / passo).astype(int), axis=0, return_index=True)[1]; return I[u], B[u]


# ---------------------------------------------------------------- 1 e 2: as malhas
def poses(C, q):
    """Posição e giro de cada osso no quadro, no eixo da pessoa."""
    a = np.radians(C['pe'][q, 3]); c, s = np.cos(a), np.sin(a); Y = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]); return (C['P'][q] - C['pe'][q, :3]) @ Y, Y.T @ matriz(C['Q'][q])


def malhas(arg):
    raiz, pessoa, arqs = arg; Mo = Modelo(pessoa, os.path.dirname(raiz)); C = le_csv(f'{raiz}trabalho-{pessoa}.csv'); passo = 15; R = []; liga = None; am = {}
    for arq in arqs:
        k = int(re.search(r'-(\d+)\.bin$', arq).group(1)); partes = le_bin(arq); _, V, uv, T = partes[0]; P, G = poses(C, min(k * passo, len(C['P']) - 1)); I = C['I']; pos = lambda b, x: P[I[b]] + G[I[b]] @ Mo.rot[b].T @ (x - Mo.at[b])
        if liga is None:
            liga = Mo.veste(uv, (V, P, G, I)); casa = (liga >= 0).mean(); W = Mo.W[np.maximum(liga, 0)]; dono = W.argmax(1); bracos = [IDX[s + b] for s in ('Left', 'Right') for b in ('UpperArm', 'LowerArm', 'Hand')]; r = np.isin(dono, bracos); Tc = T[~r[T].any(1)]
            limpo = [np.where(W[:, [IDX[s + 'LowerArm'], IDX[s + 'Hand']]].sum(1) > .9)[0] for s in ('Left', 'Right')]; repouso = Solido(Mo.V[liga], Tc)
            limpo = [i[np.unique(np.round(Mo.V[liga[i]], 5), axis=0, return_index=True)[1]] for i in limpo]; limpo = [i[repouso.voltas(Mo.V[liga[i]]) < .3] for i in limpo]        # quem já nasce dentro (punho sob a capa) não conta
            unico = np.unique(np.round(Mo.V[liga], 5), axis=0, return_index=True)[1]
        # confere o casamento entre a captura e o modelo: a pele refeita com os pesos tem de cair na capturada
        x = np.where((liga >= 0) & (Mo.puro[liga] > .999) & np.isin(dono, [IDX[b] for b in I]))[0][::7]; erro = np.median([np.linalg.norm(pos(NOMES[dono[i]], Mo.V[liga[i]]) - V[i]) for i in x]) * 1000 if len(x) > 20 else 99.
        corpo = Solido(V, T); q = dict(k=k, erro=erro, casa=casa, obj={}, membro={})
        punho = {s: pos(s + 'Hand', np.array(Mo.mao[m]['at'])) for s, m in (('Left', 'E'), ('Right', 'D')) if m in Mo.mao}; boca = pos('Head', Mo.boca) if Mo.boca is not None else None
        for nome, Vo, _, To in partes[1:]:
            if len(Vo) == 0 or np.ptp(Vo, axis=0).max() < .02: continue
            if nome not in am: am[nome] = espalha(Vo, To)
            i, b = am[nome]; S = (Vo[To[i]] * b[..., None]).sum(1); d = {s: np.linalg.norm(S - p, axis=1).min() for s, p in punho.items()}; s = min(d, key=d.get) if d else None; s = s if s and d[s] < .04 else None
            # a mão que segura e a boca não contam
            def solto(pele_v, p):
                fora = np.zeros(len(p), bool)
                if s: fora |= np.isin(dono[pele_v], [IDX[s + 'Hand'], IDX[s + 'LowerArm']]) & (np.linalg.norm(V[pele_v] - punho[s], axis=1) < MAO_M)
                if boca is not None and nome in ('Pipe', 'Lollipop'): fora |= np.linalg.norm(p - boca, axis=1) < BOCA_M
                return ~fora
            lo, hi = V.min(0), V.max(0); c = np.where(((S > lo) & (S < hi)).all(1))[0]; c = c[corpo.voltas(S[c]) > .5]; D, J = corpo.longe(S[c]); v = T[J, 0]; ok = solto(v, S[c]); lab = D[~ok & (np.linalg.norm(S[c] - boca, axis=1) < BOCA_M)] * 1000 if boca is not None and nome in ('Pipe', 'Lollipop') else []; c, D, v = c[ok], D[ok] * 1000, v[ok]
            o = Solido(Vo, To); e = unico[((V[unico] > Vo.min(0)) & (V[unico] < Vo.max(0))).all(1)]; e = e[(np.linalg.norm(V[e][:, None] - o.bc, axis=2) < o.br + .03).any(1)]; e = e[o.voltas(V[e]) > .5]; Dv = o.longe(V[e])[0] * 1000; ok = solto(e, V[e]); e, Dv = e[ok], Dv[ok]
            parte = np.bincount(dono[np.concatenate([v, e])], minlength=len(NOMES)); onde = FALA[NOMES[parte.argmax()]] if parte.any() else '-'; f = int(D.argmax()) if len(D) else -1
            q['obj'][nome] = dict(n=len(c), fr=len(c) / len(S), mm=D.max() if len(D) else 0., nv=len(e), frv=len(e) / len(unico), mmv=Dv.max() if len(e) else 0., onde=onde, boca=max(lab, default=0.), folga=0. if s or len(c) else corpo.longe(S[::max(len(S) // 400, 1)])[0].min() * 1000, at=S[c[f]].round(3).tolist() if f >= 0 else V[e[Dv.argmax()]].round(3).tolist() if len(e) else None, mao=s)
        tronco = Solido(V, Tc)
        for s, i in zip(('Left', 'Right'), limpo):
            d = i[tronco.voltas(V[i]) > .5]; D, J = tronco.longe(V[d]); D *= 1000; alvo = np.bincount(dono[Tc[J, 0]], minlength=len(NOMES)); quem = np.bincount(dono[d], minlength=len(NOMES)); f = D.argmax() if len(D) else -1
            q['membro'][s] = dict(n=len(d), fr=len(d) / max(len(i), 1), mm=D.max() if len(d) else 0., onde=(FALA[NOMES[quem.argmax()]] + ' em ' + FALA[NOMES[alvo.argmax()]]) if len(d) else '-', at=V[d[f]].round(3).tolist() if f >= 0 else None)
        R.append(q)
    return pessoa, 'malha', R


# ---------------------------------------------------------------- 3 a 6: os ossos
def lamina(arg):
    raiz, pessoa, arquivos = arg; r = []
    for f in arquivos:
        P = le_bin(f); S = [p for p in P if p[0] == 'Greatsword']
        if not S: continue
        C = Solido(P[0][1], P[0][3]); V = S[0][1]; c = V.mean(0); w = np.linalg.svd(V - c, full_matrices=False)[2]; e = w[0] if w[0][1] < 0 else -w[0]; t = (V - c) @ e
        q = t - t[np.abs((V - c) @ w[1]).argmax()]; d = (q > .10) & (C.voltas(V) > .5); r.append((float(C.longe(V)[0][d].max()) * 1000 if d.any() else 0., os.path.basename(f)[-8:-4], float(np.degrees(np.arccos(abs(e[1]))))))
    return pessoa, 'lamina', r


def trechos(m):
    d = np.diff(np.concatenate([[0], m.astype(int), [0]])); return list(zip(np.where(d == 1)[0], np.where(d == -1)[0]))


def ossos(arg):
    raiz, pessoa, parte, martelo = arg; C = le_csv(f'{raiz}{parte}-{pessoa}.csv'); Mo = Modelo(pessoa, os.path.dirname(raiz)); I, P, Q = C['I'], C['P'], C['Q']; n = len(P); G = matriz(Q); r = dict(parte=parte, n=n)
    if C['aro'] is not None and C['aro'].min() < .9: r['aro'] = (float(C['aro'].min()) * 1000, int(C['aro'].argmin()), int((C['aro'] < -.002).sum()))
    DL = {b: G[:, I[b]] @ Mo.rot[b].T for b in I}; osso = lambda a, b: uni(P[:, I[b]] - P[:, I[a]]); J = r['juntas'] = {}
    for s in ('Left', 'Right'):
        l = 'E' if s == 'Left' else 'D'
        for a, b, c, frente, nome in (('UpperArm', 'LowerArm', 'Hand', 1, 'cotovelo '), ('UpperLeg', 'LowerLeg', 'Foot', -1, 'joelho ')):
            u = uni(Mo.at[s + b] - Mo.at[s + a]); h = uni(np.cross(u, [0, 0, frente])); d = np.einsum('nji,nj->ni', DL[s + a], osso(s + b, s + c)); J[nome + l] = np.degrees(np.arctan2(np.cross(u, d) @ h, d @ u))
        dedos, polegar, palma = (DL[s + 'Hand'] @ e for e in Mo.eixos(s)); d = osso(s + 'LowerArm', s + 'Hand'); t = np.degrees(np.arccos(np.clip((d * dedos).sum(1), -1, 1))); x, y = -(d * palma).sum(1), -(d * polegar).sum(1); h = np.maximum(np.hypot(x, y), 1e-9)
        J['flexão ' + l] = t * x / h; J['desvio ' + l] = t * y / h        # o ângulo entre antebraço e mão, repartido entre a palma e o polegar
    f = np.einsum('nji,njk->nik', DL['Chest'], DL['Head'])[:, :, 2]; J['pescoço'] = np.degrees(np.arctan2(f[:, 0], f[:, 2]))
    r['osso'] = max((float(np.ptp(k) / k.mean()) * (np.ptp(k) * 1000 > OSSO_MM), float(np.ptp(k)) * 1000, b) for b, a in PAI.items() for k in [np.linalg.norm(P[:, I[b]] - P[:, I[a]], axis=1)])
    # 4 suavidade
    m = P[:, I['RightHand'], 1]; vy = np.gradient(m) * QUADROS; bate = np.zeros(n, bool)
    if martelo:
        for i in range(1, n - 1):
            if (m[i] - m[i - 1]) * QUADROS < -.6 and (m[i + 1] - m[i]) * QUADROS > -.15: bate[max(i - 2, 0):i + 3] = True
    r['batidas'] = len(trechos(bate)); r['v'] = {}; r['a'] = {}; r['estalo'] = []; r['parado'] = {}; jan = int(PARADO_S * QUADROS)
    for b in I:
        L = vezes(Q[:, I[PAI[b]]], Q[:, I[b]]) if b in PAI else Q[:, I[b]]; w = giro(vezes(L[:-1], L[1:])) * QUADROS; v = np.linalg.norm(w, axis=1); a = np.linalg.norm(np.diff(w, axis=0), axis=1) * QUADROS; livre = np.ones(n, bool)
        if b in ('RightShoulder', 'RightUpperArm', 'RightLowerArm', 'RightHand', 'Spine', 'Head'): livre = ~bate
        i = int(v.argmax()); r['v'][b] = (float(v[i]), i + 1); z = np.where(livre[1:-1], a, 0); i = int(z.argmax()); r['a'][b] = (float(z[i]), i + 1)
        for i in np.where(z > (ESTALO_PERNA if parte.startswith('anda') and re.search('Leg|Foot|Toes', b) else ESTALO))[0]:
            viz = np.concatenate([a[max(i - 9, 0):max(i - 1, 0)], a[i + 2:i + 10]])
            if len(viz) and a[i] > ESTALO_VEZES * np.median(viz) and a[i] >= a[max(i - 1, 0):i + 2].max(): r['estalo'].append((float(a[i]) / QUADROS ** 2, b, i + 1))
        # parado: numa janela de 1 s, nem o giro nem o lugar no mundo saem do começo dela
        if n > jan and not re.match('anda', parte):
            quieto = np.ones(n - jan, bool)
            for k in range(3, jan + 1, 3): quieto &= (np.linalg.norm(giro(vezes(Q[:n - jan, I[b]], Q[k:n - jan + k, I[b]])), axis=1) < PARADO_GRAUS) & (np.linalg.norm(P[k:n - jan + k, I[b]] - P[:n - jan, I[b]], axis=1) * 1000 < PARADO_MM)
            t = np.zeros(n, bool)
            for i in np.where(quieto)[0]: t[i:i + jan + 1] = True
            r['parado'][b] = float(t.mean())
    # tranco do corpo inteiro (o martelo que bate não conta)
    r['tranco'] = []
    for b in ('Hips', 'Head'):
        w = np.linalg.norm(np.diff(P[:, I[b]], axis=0), axis=1) * 1000
        if n > 8:
            viz = np.max([w[0:-4], w[1:-3], w[3:-1], w[4:]], axis=0); m = w[2:-2]
            r['tranco'] += [(float(m[i]), float(viz[i]), b, int(i) + 3) for i in np.where((m > TRANCO_MM) & (m > TRANCO_VEZES * viz) & ~bate[3:len(m) + 3])[0]]
    # 5 pé no chão
    anda = parte.startswith('anda'); esc = []
    for s in ('Left', 'Right'):
        L = [P[:, I[s + b]] for b in ('Toes', 'Foot')]; h = L[0][:, 1] - C['pe'][:, 1]; vel = np.abs(np.gradient(L[0][:, 1])) * QUADROS; em_pe = np.isin(C['clipe'], ('Sleep', 'Sit'), invert=True) if anda else np.ones(n, bool)
        apoio = (h < np.percentile(h[em_pe], 3) + .025) & (vel < .25) & em_pe; reto = np.abs(np.gradient(np.unwrap(C['pe'][:, 3], period=360))) * QUADROS < 60; marcha = (C['fase'] == 'Walking') & (C['clipe'] == 'Walk') & reto & anda
        for i, j, m in [(i + 2, j - 2, m) for m in (True, False) for i, j in trechos(apoio & (marcha == m))]:        # a chegada e a saída do pé ainda são passo
            if j - i < 4: continue
            d = min(max(np.linalg.norm(p[i:j][:, [0, 2]] - p[k, [0, 2]], axis=1).max() for k in (i, j - 1)) for p in L); esc.append((float(d) * 100, FALA[s + 'Foot'], i, j, C['clipe'][(i + j) // 2], 'marcha' if m else 'troca' if anda else 'posto'))
    r['pe'] = sorted(esc, reverse=True)
    # 6 laço e balanço do tronco
    if parte in ('trabalho', 'boca'):
        tr = [I[b] for b in ('Hips', 'Spine', 'Chest')]; x = np.concatenate([giro(vezes(np.broadcast_to(Q[:1, i], Q[:, i].shape), Q[:, i])) for i in tr] + [(P[:, tr[2]] - P[0, tr[2]]) * 100], 1); des = np.sqrt(((x - x.mean(0)) ** 2).sum(1).mean() * 2); ate = min(n - 60, int(n * .75))
        e = np.array([np.sqrt(((x[k:] - x[:-k]) ** 2).sum(1).mean()) for k in range(1, ate)]) / max(des, 1e-9); e = np.concatenate([[0], e]); sai = int(np.argmax((e > .5) & (np.gradient(e) <= 0))); r['laco'] = None; r['laco_perto'] = (float(e[sai:].min()), (sai + int(e[sai:].argmin())) / QUADROS)
        for k in range(max(sai, 1), ate - 1):
            if e[k] < .25 and e[k] <= e[k - 1] and e[k] <= e[k + 1]: r['laco'] = (k / QUADROS, float(e[k])); break
        up = DL['Chest'][:, :, 1]; lado = np.degrees(np.arctan2(up[:, 0], up[:, 1])), np.degrees(np.arctan2(up[:, 2], up[:, 1])); a = np.radians(C['pe'][:, 3]); fr = np.stack([np.sin(a), 0 * a, np.cos(a)], 1); di = np.stack([np.cos(a), 0 * a, -np.sin(a)], 1)
        r['balanco'] = tuple(float(np.ptp(np.degrees(np.arctan2((up * e).sum(1), up[:, 1])))) for e in (fr, di))
    r['juntas'] = {k: (float(v.min()), int(v.argmin()), float(v.max()), int(v.argmax())) for k, v in J.items()}; return pessoa, 'ossos', r


# ---------------------------------------------------------------- a tabela
def relato(pessoa, M, O, A):
    L = []; ruim = 0

    def diz(ok, nome, txt):
        nonlocal ruim; ruim += not ok; L.append(f"  {'PASSA' if ok else 'FALHA'}  {nome:<22} {txt}")
    print(f'\n== {pessoa} ' + '=' * (100 - len(pessoa)))
    if M:
        M.sort(key=lambda q: q['k']); erro = np.median([q['erro'] for q in M]); casa = M[0]['casa']
        if casa < .98 or erro > 2: diz(False, 'captura x modelo', f'o modelo mudou depois da captura? {casa:.0%} dos vértices casam, pele a {erro:.1f} mm: refaça a captura ou ponha o modelo dela em modelos/')
        for o in sorted({k for q in M for k in q['obj']}):
            S = [(q['obj'][o], q['k']) for q in M if o in q['obj']]; conta = lambda d: max(d['mm'] if d['n'] >= MINIMO else 0, d['mmv'] if d['nv'] >= MINIMO else 0); p, k = max(S, key=lambda x: conta(x[0])); mal = [d for d, _ in S if conta(d) > OBJETO_MM]
            onde = {}
            for d, _ in S:
                if conta(d) > OBJETO_MM: onde[d['onde']] = onde.get(d['onde'], 0) + 1
            diz(not mal, COISA.get(o, o) + ' x pele', f"até {conta(p):.0f} mm em {len(mal)} de {len(S)} quadros" + (f"; pior no {k:02d} ({p['onde']}, {p['fr']:.1%} do objeto dentro, {p['frv']:.2%} da pele no objeto, em {p['at']}); onde: " + ', '.join(f'{a} {b}x' for a, b in sorted(onde.items(), key=lambda x: -x[1])) if mal else f"; vai no corpo com {min(d['folga'] for d, _ in S):.0f} mm de folga" if any(d['folga'] for d, _ in S) else '') + (f"; na boca entra {max(d['boca'] for d, _ in S):.0f} mm (não conta)" if any(d['boca'] for d, _ in S) else ''))
        for s, nome in (('Left', 'braço E x corpo'), ('Right', 'braço D x corpo')):
            S = [(q['membro'][s], q['k']) for q in M]; conta = lambda d: d['mm'] if d['n'] >= MINIMO else 0; p, k = max(S, key=lambda x: conta(x[0])); mal = sum(conta(d) > MEMBRO_MM for d, _ in S)
            diz(not mal, nome, f'até {conta(p):.0f} mm em {mal} de {len(S)} quadros' + (f"; pior no {k:02d} ({p['onde']}, {p['fr']:.1%} do antebraço e da mão, em {p['at']})" if conta(p) else ''))
    if A: p = max(A); diz(p[0] <= LAMINA_MM, 'perna x espada', f'até {p[0]:.0f} mm ao andar (quadro {p[1]}); inclinada de {min(a[2] for a in A):.0f} a {max(a[2] for a in A):.0f} graus')
    if not O: return ruim, L
    junta = lambda k: (min((r['juntas'][k][0], r['parte'], r['juntas'][k][1]) for r in O), max((r['juntas'][k][2], r['parte'], r['juntas'][k][3]) for r in O)); q = lambda x: f'{x[0]:.0f} ({x[1]} q{x[2]})'
    for nome, (lo, hi) in (('cotovelo', COTOVELO), ('joelho', JOELHO), ('flexão', (-PULSO_FLEXAO, PULSO_FLEXAO)), ('desvio', (-PULSO_DESVIO, PULSO_DESVIO)), ('pescoço', (-PESCOCO, PESCOCO))):
        for l in (' E', ' D') if nome != 'pescoço' else ('',):
            a, b = junta(nome + l); fora = [r['parte'] for r in O if r['juntas'][nome + l][0] < lo or r['juntas'][nome + l][2] > hi]; diz(not fora, dict(flexão='pulso flexão', desvio='pulso desvio').get(nome, nome) + l, f'de {q(a)} a {q(b)} graus' + ('; fora em: ' + ', '.join(fora) if fora else ''))
    A = [(r['aro'][0], r['parte'], r['aro'][1], r['aro'][2]) for r in O if 'aro' in r]
    if A: p = min(A); diz(p[0] >= -2, 'concha x caldeirão', f'o cabo chega a {p[0]:.0f} mm do ferro ({p[1]} q{p[2]}); dentro dele em {sum(a[3] for a in A)} quadros')
    o = max((r['osso'] + (r['parte'],) for r in O)); diz(o[0] <= OSSO_PARTE or o[1] <= OSSO_MM, 'osso constante', f'varia até {o[1]:.1f} mm, {o[0]:.1%} (o que chega em {FALA[o[2]]}, {o[3]})' if o[0] else f'todos variam menos de {OSSO_MM:.0f} mm')
    v = max((x[0], b, r['parte'], x[1]) for r in O for b, x in r['v'].items()); a = max((x[0], b, r['parte'], x[1]) for r in O for b, x in r['a'].items()); w = max((x[0], b) for r in O if r['parte'] == 'trabalho' for b, x in r['v'].items()) if any(r['parte'] == 'trabalho' for r in O) else None
    diz(v[0] <= VELOCIDADE, 'velocidade', f'{v[0]:.0f} graus/s ({FALA[v[1]]}, {v[2]} q{v[3]})' + (f'; no trabalho {w[0]:.0f} ({FALA[w[1]]})' if w else '')); diz(a[0] <= ACELERACAO, 'aceleração', f'{a[0]:.0f} graus/s2 ({FALA[a[1]]}, {a[2]} q{a[3]})')
    E = []
    for r in O:
        e = sorted(r['estalo'], reverse=True)
        if e: E.append(f"{r['parte']} {len({i for _, _, i in e})} quadros (pior {e[0][0]:.1f} graus num quadro, {FALA[e[0][1]]} q{e[0][2]})")
    diz(not E, 'estalos', '; '.join(E) if E else 'nenhum'); perna = [b for b in NOMES if re.search('Leg|Foot|Toes', b)]
    T = sorted(((x[0], x[1], x[2], r['parte'], x[3]) for r in O for x in r['tranco']), reverse=True); diz(not T, 'tranco do corpo', '; '.join(f'{FALA[b]} {a:.1f} mm num quadro ({p} q{i}; vizinhos {v:.1f})' for a, v, b, p, i in T[:4]) if T else 'nenhum')
    D = {b: max(((r['parado'][b], r['parte']) for r in O if b in r['parado']), default=(0, '')) for b in NOMES}; mal = sorted(((x, b, p) for b, (x, p) in D.items() if x > PARADO_PARTE and b not in perna), reverse=True); pes = sorted(((x, b) for b, (x, _) in D.items() if x > PARADO_PARTE and b in perna), reverse=True)
    diz(not mal, 'osso parado > 1 s', (', '.join(f'{FALA[b]} {x:.0%} ({p})' for x, b, p in mal[:5]) if mal else 'nenhum do tronco, dos braços e da cabeça') + ('; pernas (não conta): ' + ', '.join(f'{FALA[b]} {x:.0%}' for x, b in pes[:3]) if pes else ''))
    for nome, tipo, lim in (('pé em marcha', 'marcha', PE_APOIO_CM), ('pé ao partir e chegar', 'troca', PE_APOIO_CM), ('pé no posto', 'posto', PE_PARADO_CM)):
        S = [(x[0], x[1], r['parte'], x[2], x[3], x[4]) for r in O for x in r['pe'] if x[5] == tipo]; mal = [x for x in S if x[0] > lim]
        if S: p = max(S); diz(not mal, nome, f"escorrega até {p[0]:.1f} cm ({p[1]}, {p[2]} q{p[3]}-{p[4]}, clipe {p[5]})" + (f'; {len(mal)} de {len(S)} apoios acima de {lim:.0f} cm, mediana {np.median([x[0] for x in S]):.1f}' if tipo != 'posto' else '; fora em: ' + ', '.join(sorted({x[2] for x in mal})) if mal else ''))
    for r in O:
        if 'balanco' not in r: continue
        e, t = r['laco_perto']; diz(not r['laco'] or r['laco'][0] >= LACO_S, 'laço do tronco', f"{r['parte']}: " + (f"repete a cada {r['laco'][0]:.2f} s (sobra {r['laco'][1]:.0%} de diferença)" if r['laco'] else f'não repete em {r["n"] * .75 / QUADROS:.0f} s (mais parecido aos {t:.1f} s, com {e:.0%} de diferença)'))
        b = max(r['balanco']); diz(BALANCO[0] <= b <= BALANCO[1], 'balanço do tronco', f"{r['parte']}: {r['balanco'][0]:.1f} graus para a frente, {r['balanco'][1]:.1f} para o lado")
    return ruim, L


def main():
    if len(sys.argv) < 2: print(__doc__); return 2
    pasta = sys.argv[1]; ids = [x for a in sys.argv[2:] for x in a.split(',') if x]; tarefas = []; achados = {}; raiz = None
    for f in sorted(glob.glob(os.path.join(pasta, '*.csv'))):
        m = re.match(r'(.+-|)(anda-\d+|trabalho|boca|olhos|fala)-(\w+)\.csv$', os.path.basename(f))
        if m and (not ids or m[3] in ids) and raiz in (None, os.path.join(pasta, m[1])): raiz = os.path.join(pasta, m[1]); achados.setdefault(m[3], []).append(m[2])
    for p in [i for i in ids if i not in achados]: print('sem captura de', p)
    if not achados: print('nenhum CSV de -zxatores em', pasta); return 2
    ordem = [i for i in ids if i in achados] or sorted(achados, key=lambda p: (['matinta', 'justino', 'carmem', 'jorge', 'cosme'] + [p]).index(p))
    for p in ordem:
        b = sorted(glob.glob(f'{glob.escape(raiz)}malha-{p}-*.bin')); martelo = bool(b) and any(x[0] == 'Hammer' for x in le_bin(b[0]))
        if 'trabalho' in achados[p]: tarefas += [(malhas, (raiz, p, b[i::8])) for i in range(8) if b[i::8]]
        elif b: print(p, ': há malha mas falta o CSV do trabalho; atravessamento não medido')
        b = [f for f in sorted(glob.glob(f'{glob.escape(raiz)}passo-{p}-*.bin')) if p == 'jorge']; tarefas += [(lamina, (raiz, p, b[i::8])) for i in range(8) if b[i::8]]
        tarefas += [(ossos, (raiz, p, x, martelo)) for x in sorted(achados[p])]
    R = {p: ([], [], []) for p in ordem}
    with Pool(min(len(tarefas), max((os.cpu_count() or 4) - 4, 2), 24)) as pool:
        for x in [pool.apply_async(f, (a,)) for f, a in tarefas]:
            p, tipo, r = x.get(); R[p][1].append(r) if tipo == 'ossos' else R[p][0 if tipo == 'malha' else 2].extend(r)
    total = 0; resumo = []
    for p in ordem:
        ruim, L = relato(p, *R[p]); print('\n'.join(L)); total += ruim; resumo.append(f'{p} {ruim} de {len(L)}')
    print('\nfalhas:', '; '.join(resumo)); return 1 if total else 0


if __name__ == '__main__':
    for v in ('OPENBLAS_NUM_THREADS', 'OMP_NUM_THREADS'): os.environ.setdefault(v, '1')
    sys.stdout.reconfigure(encoding='utf-8'); sys.exit(main())

"""O que o visualizador sabe abrir: as fichas de Tools/Visualizador/fichas (o que está em aprovação) e, sozinho, todo modelo que o jogo já tem.

Peça nova: crie fichas/<id>.json. Basta {"titulo": "...", "blend": "Builds/assunto/peca.blend"}; o resto (grupo, pecas, materiais, tambem, mascaras, formas, expressoes, mexe) é opcional."""
import json, os, re, unicodedata
AQUI = os.environ.get('EXZEL_VIS_DIR', os.path.dirname(os.path.abspath(__file__))).replace('\\', '/'); RAIZ = os.path.dirname(os.path.dirname(AQUI)); JOGO = RAIZ + '/Zeldexile/Assets/Zeldexile'; REC = JOGO + '/Resources'; PELE = REC + '/Models/Skinned/'; NAT = REC + '/Models/Nature/'; PROP = REC + '/Models/Props/'; TEX = REC + '/Textures/'
ROUPAS = [('Cabelos', '^Cabelo'), ('Roupas: chapéus, elmos e diademas', '^(Chapéu|Elmo|Diadema|Boné|Faixa|Touca|Capuz)'), ('Roupas: camisas, peitorais e jaquetas', '^(Camisa|Blusa|Gibão|Peitoral|Jaqueta|Couraça|Colete|Capa)'), ('Roupas: macacões e vestidos', '^(Macacão|Vestido)'), ('Roupas: calças e saias', '^(Calça|Perneira|Saia|Bermuda)'), ('Roupas: luvas', '^(Luva|Braçadeira)'), ('Roupas: botas e calçados', '^(Bota|Alpercata|Sandália|Sapato|Tamanco)'), ('Roupas: correias e adornos', '')]
GRUPOS = ['Em aprovação'] + [g for g, _ in ROUPAS] + ['Heróis', 'Moradores', 'Criaturas', 'Objetos', 'Árvores', 'Plantas e pedras', 'Esculturas e ruínas', 'Peixes']
cam = lambda p: p.replace('JOGO', PELE[:-1], 1) if p.startswith('JOGO') else p if ':' in p else RAIZ + '/' + p
# as cores do cabelo da Anahí, de HeroMaterials.Hair
CABELO = dict(base=[.292, .234, .396], ponta=[.424, .340, .566], mecha=[.225, .176, .275, .40], fundo=[.158, .121, .218])
NOMES = dict(bugio='Bugio', cachorro='Sereno, o cachorro', cavalo='Cavalo', flamirubu='Flamirubu', goblin='Goblin', ipupiara='Ipupiara', mapinguari='Mapinguari', troll='Troll da Lapa', vaca='Vaca', base_homem='Corpo base, homem', base_mulher='Corpo base, mulher', damiao='Damião', tiao='Tião', cosme_noite='Cosme, à noite', jorge_noite='Jorge, à noite',
    atabaque='Atabaque do Jorge', bau_do_heroi='Baú do herói', cajado_arara='Cajado da Arara-azul', frutas='Frutas', frutas_monte='Frutas de monte', jarros='Jarros de cerâmica', jura_de_guaraci='Jura de Guaraci', oferenda='Oferenda da encruzilhada', sela_boiadeiro='Sela do boiadeiro', tenda_trancadeira='Tenda da trançadeira', bau='Baú simples', portao='Portão', andira='Andirá-lume',
    guardia='Guardiã', mao='Mão', onca='Onça', poco='Poço', sinocaido='Sino caído', torreao='Torreão', cabeca='Cabeça', tracaja='Tracajá', tucunare='Tucunaré', arvore='Árvore da ilha', monolito='Monolito', macico='Maciço', ponte_tabua='Ponte, tábua', ponte_corda='Ponte, corda', ponte_pilar='Ponte, pilar', ponte_poste='Ponte, poste', ponte_viga='Ponte, viga', tronco_caido='Tronco caído', pilar_cobre='Pilar de cobre', muro_fundo='Muro do fundo', arvore_copa='Árvore do vale', ipe_rosa='Ipê-rosa', ipe_amarelo='Ipê-amarelo', jacaranda='Jacarandá', jequitiba='Jequitibá', manaca='Manacá', arvore_seca='Árvore seca', galho='Galho', junco='Junco')
PARTES = dict(Calca='Calça', Oculos='Óculos', Macacao='Macacão', Chapeu='Chapéu', Gibao='Gibão', Maos='Mãos', Baixo='Roupa de baixo, baixo', Cima='Roupa de baixo, cima', pecas='Peças', bastao='Bastão', bone='Boné', couraca='Couraça', espada='Espada', CabeloChapeu='Cabelo com chapéu', CorreiaJaqueta='Correia da jaqueta', CorreiaMacacao='Correia do macacão')
CONJ = ('Ar', 'Co', 'Ja', 'Vq', 'So', 'ExBasico', 'ExFrio', 'ExVaqueiro')
bonito = lambda s: NOMES.get(s) or (lambda m: (NOMES.get(m[1], m[1].replace('_', ' ').capitalize()) + ' ' + str(int(m[2]) + 1)) if m else s.replace('_', ' ').capitalize())(re.match(r'(.+)_(\d+)$', s))
def parte(o, arq):                                             # Anahi_ArBotas -> Botas; arbusto_0~Folhagem 1@leaf -> Folhagem
    o = o.split('.')[0]
    if '~' in o: return re.sub(r'[ _.-]*[-\d. ]+$', '', o.split('~')[1].split('@')[0]) or 'Peça'
    if o.lower() == arq: return 'Corpo'
    o = re.sub('^(Anahi|Kaya|Homem|Mulher|%s)_' % re.escape(arq.split('_')[0]), '', o)
    for c in CONJ:
        if o.startswith(c) and len(o) > len(c) and o[len(c)].isupper(): o = o[len(c):]; break
    return PARTES.get(o) or (o[:1].upper() + o[1:]).replace('_', ' ')
def _heroi(q, nome):
    base, rig = PELE + q + '.fbx', PELE + q + '_rig.json'; nu = ['Corpo', 'Rosto', 'Olhos']; P = q.capitalize() + '_'; sai = []
    def um(id_, tit, arq, so, tira=(), apaga=(), mais=()):
        cons = [dict(arq=base, so=[P + n for n in nu + list(mais)])]
        if arq: cons.append(dict(arq=PELE + arq + '.fbx', so=so))
        sai.append(dict(id=id_, titulo=tit, grupo='Heróis', como='fbx', heroi=q, fbx=cons, tira=list(tira), apaga=list(apaga), jsons=[rig] + ([PELE + arq + '.json'] if arq else [])))
    veste = ['Camisa', 'Calca', 'Alpercatas', 'Correia', 'Cabelo']
    um(q, nome + ', roupa de linho', None, None, mais=veste); fora = ('Par', 'Curta')
    um(q + '_vaqueiro', nome + ', vaqueiro', q + '_vaqueiro', None, fora, mais=['Alpercatas'])
    um(q + '_corticeira', nome + ', Traje da Corticeira', q + '_corticeira', None, fora, mais=['Cabelo'])
    um(q + '_jacaranda', nome + ', Traje do Jacarandá', q + '_jacaranda', None, fora)
    if q == 'anahi':
        um('anahi_araraazul', 'Anahí, Traje da Arara-azul', 'anahi_araraazul', None, fora, ['Anahi_ArJaqueta', 'Anahi_ArCorreiaJaqueta'], ['Cabelo'])
        um('anahi_solto', 'Anahí, cabelo solto', 'anahi_solto', ['Anahi_SoCabelo'], mais=veste[:4])
    for c, t in (('ExBasico', 'luvas e botas simples'), ('ExFrio', 'luvas e botas de frio'), ('ExVaqueiro', 'luvas e botas de vaqueiro')): um(q + '_' + c.lower(), nome + ', ' + t, q + '_extremos', [P + c + 'Luvas', P + c + 'Botas'], mais=['Camisa', 'Calca', 'Cabelo'])
    return sai
# cada roupa e cada cabelo sozinhos: a peça usa o pacote já convertido de quem a veste ('pai') e só escolhe que partes mostrar ('foco')
CONJUNTOS = {'': ('de linho', 'Camisa Calça Alpercatas Correia Cabelo'), '_vaqueiro': ('de vaqueiro', 'Chapéu Gibão Perneira Correia Cabelo'), '_corticeira': ('da Corticeira', 'Diadema Peitoral Calça Luvas Botas Correia'), '_jacaranda': ('do Jacarandá', 'Chapéu Peitoral Calça Luvas Botas Correia Cabelo'),
    '_exbasico': ('simples', 'Luvas Botas'), '_exfrio': ('de frio', 'Luvas Botas'), '_exvaqueiro': ('de vaqueiro', 'Luvas Botas'), '_araraazul': ('da Arara-azul', 'Macacão|Jaqueta|Luvas|Botas|Correia do macacão|Correia da jaqueta'), '_solto': ('', 'Cabelo')}
FIOS = {'kaya': 'Cabelo, Kaya', 'anahi': 'Rabo de cavalo, Anahí', 'anahi_solto': 'Cabelo solto, Anahí', '_vaqueiro': 'Cabelo com chapéu de vaqueiro, ', '_jacaranda': 'Cabelo com chapéu do Jacarandá, '}
def _sem(s): return re.sub('[^a-z]+', '_', unicodedata.normalize('NFD', s.lower()).encode('ascii', 'ignore').decode())
def armario(item):
    """Um corpo, uma tabela de ossos e todas as máscaras do mesmo herói."""
    hero = item['heroi']
    outfits = [x for x in lista().values() if x.get('heroi') == hero]
    files, parts, sets, sources = {}, {}, {}, {}
    for outfit in outfits:
        active = sets[outfit['id']] = []
        for f, path in zip(outfit['fbx'], outfit['jsons']):
            if not os.path.isfile(path): continue
            if path not in files:
                files[path] = dict(arq=f['arq'], so=[])
                with open(path, encoding='utf-8') as stream:
                    sources[path] = json.load(stream)['pecas']
            for row in sources[path]:
                ob = row['malha']
                if f['so'] and ob not in f['so']: continue
                if not f['so'] and ob.endswith(tuple(outfit['tira'])): continue
                if ob not in files[path]['so']: files[path]['so'].append(ob)
                name = parte(ob, hero)
                key = name if f['arq'] == PELE + hero + '.fbx' else ob
                parts.setdefault(key, dict(nome=key, objetos=[ob], fixo=row['lugar'] in ('corpo','rosto','olhos'),
                                           lugar=row['lugar'], parte=name, conjunto=outfit['id']))
                if ob not in outfit['apaga']: active.append(key)
    return dict(item, id='armario_' + hero, fbx=list(files.values()), jsons=list(files),
                armario=dict(partes=parts, trajes=sets, heroi=hero))

def _parte(pai, nome, titulo): return dict(id=pai['id'] + '-' + _sem(nome), titulo=titulo, grupo=next(g for g, r in ROUPAS if re.match(r, nome)), como='parte', pai=pai, foco=[nome])
def partes(L):
    r = []; P = {x['id']: x for x in L}
    for q, nome in (('kaya', 'Kaya'), ('anahi', 'Anahí')):
        for c, (de, ps) in CONJUNTOS.items():
            if q + c in P: r += [_parte(P[q + c], p, (FIOS.get(q + c) or FIOS[c] + nome) if p == 'Cabelo' else f'{p}, {nome}' if p == 'Alpercatas' else f"{p}{' da roupa' if p == 'Correia' and not c else ''} {de}, {nome}") for p in (ps.split('|') if '|' in ps else ps.split())]
    r += [_parte(P[m], p, t) for m, p, t in (('cosme_noite', 'Boné', 'Boné, Cosme à noite'), ('jorge_noite', 'Couraça', 'Couraça, Jorge à noite')) if m in P]
    for x in L:                                                 # gente em aprovação: as partes da própria ficha
        if x['como'] == 'ficha' and x['F'].get('formas'): r += [_parte(x, p['nome'], f"{p['nome']}, {x['titulo']} (em aprovação)") for p in x['F']['pecas'] if not p.get('fixo')]
    return r
def _fbx(p, grupo, tira=()): n = os.path.basename(p)[:-4]; return dict(id=n, titulo=bonito(n), grupo=grupo, como='fbx', fbx=[dict(arq=p, so=None)], tira=list(tira), apaga=[], jsons=[p[:-4] + '_rig.json'] if n.startswith('base_') else [])
def _bytes(p, grupo, jeito, id_=None, titulo=None, **k): n = os.path.basename(p)[:-6]; return dict(id=id_ or n, titulo=titulo or bonito(n), grupo=grupo, como='bytes', arq=p, jeito=jeito, **k)
def _nomes(p, forma):                                          # os nomes dentro de arvores.bytes e pedras.bytes, sem ler as malhas
    from vis_bytes import nomes
    return nomes(p, forma)
def especies():                                                # as espécies do vale, com o modelo, a altura e as cores que ModelledTree lhes dá
    t = open(JOGO + '/Scripts/Runtime/World/Region/ModelledTree.cs', encoding='utf-8').read(); num = r'([\d.]+)f'; rgb = lambda s: [float(v) for v in re.findall(num, s)]; cores = {m[1]: rgb(m[2]) for m in re.finditer(r'(\w+) = Rgb\(([^)]*)\)', t)}; r = {}
    for m in re.finditer(r'\["(\w+)"\] = (Green|Flowering|new Look)\s*[({](.*)', t):
        a = m[3]; mod = re.search(r'"([ms]\d+)"', a)[1]; alt = float(re.search(num, a)[1]); k = dict(qual=mod, alto=alt)
        if m[2] == 'Green': n = rgb(a.split('"', 2)[2])[1:4]; k['verde'] = n
        elif m[2] == 'Flowering': k['flor'] = [cores[c] if c in cores else rgb(c) for c in re.findall(r'Rgb\([^)]*\)|\b[a-z]+(?:Dark|Mid|Light)\b', a)[:3]]
        f = re.search(r'leaves: "(\w+)"', a); k['folhas_de'] = f[1] if f else None; r[m[1]] = k
    return r
_guarda = {}
def lista():
    marca = tuple(sorted((os.path.join(d, f), os.path.getmtime(os.path.join(d, f))) for d in (AQUI + '/fichas', PELE, PELE + 'Moradores', PROP, NAT, REC + '/World/Esculturas', REC + '/World/Peixes', REC + '/World/Andira') if os.path.isdir(d) for f in os.listdir(d) if f.endswith(('.json', '.fbx', '.bytes'))))
    if _guarda.get('marca') == marca: return _guarda['l']
    L = []
    for f in sorted(os.listdir(AQUI + '/fichas'), key=lambda f: -os.path.getmtime(AQUI + '/fichas/' + f)):
        if f.endswith('.json'): F = json.load(open(AQUI + '/fichas/' + f, encoding='utf-8')); L.append(dict(id=f[:-5], titulo=F['titulo'], grupo=F.get('grupo', GRUPOS[0]), como='ficha', ficha=AQUI + '/fichas/' + f, F=F))
    L += _heroi('kaya', 'Kaya') + _heroi('anahi', 'Anahí'); tem = lambda d, fim: sorted(f for f in os.listdir(d) if f.endswith(fim)) if os.path.isdir(d) else []
    L += [_fbx(PELE + 'Moradores/' + f, 'Moradores') for f in tem(PELE + 'Moradores', '.fbx') if not f.startswith('clipes')]
    L += [_fbx(PELE + f, 'Criaturas', ['_longe', '_sombra']) for f in tem(PELE, '.fbx') if not re.match('(kaya|anahi|heroi)', f)]
    if os.path.exists(REC + '/World/Andira/andira.bytes'): L.append(_bytes(REC + '/World/Andira/andira.bytes', 'Criaturas', 'andira'))
    for f in tem(PROP, '.bytes'): n = f[:-6]; L.append(_bytes(PROP + f, 'Objetos', 'frutas' if n.startswith('frutas') else 'jarros' if n == 'jarros' else 'bau' if n == 'bau_do_heroi' else 'pintado' if os.path.exists(PROP + n + '_cor.png') else 'arma'))
    if os.path.exists(NAT + 'ancia.bytes'): L.append(_bytes(NAT + 'ancia.bytes', 'Árvores', 'ancia', 'arvore_ancia_jogo', 'Árvore Anciã'))
    if os.path.exists(NAT + 'arvores.bytes'): L += [_bytes(NAT + 'arvores.bytes', 'Árvores', 'arvore', n, bonito(n), **k) for n, k in especies().items()]
    if os.path.exists(NAT + 'pedras.bytes'): L += [_bytes(NAT + 'pedras.bytes', 'Plantas e pedras', 'pedra', 'pedra_' + n, 'Pedra ' + bonito(n).lower(), qual=n) for n in _nomes(NAT + 'pedras.bytes', 'pedra')]
    L += [_fbx(NAT + f, 'Plantas e pedras') for f in tem(NAT, '.fbx') if '_lod' not in f and f.startswith(('flor_', 'folhas', 'galho', 'junco', 'ponte_', 'toco', 'tronco_caido'))]      # as outras o jogo já não lê: NatureMeshes as faz por código
    L += [_bytes(REC + '/World/Esculturas/' + f, 'Esculturas e ruínas', 'escultura') for f in tem(REC + '/World/Esculturas', '.bytes')] + [_bytes(REC + '/World/Peixes/' + f, 'Peixes', 'peixe', tex=REC + '/World/Peixes/' + f[:-6] + '.png') for f in tem(REC + '/World/Peixes', '.bytes')]
    r = {}
    for x in L + partes(L): r.setdefault(x['id'], x)
    _guarda.update(marca=marca, l=r); return r
def paleta(natureza):                                          # as cores lisas do jogo, lidas do próprio código
    t = open(JOGO + ('/Scripts/Runtime/World/Region/NaturePalette.cs' if natureza else '/Scripts/Runtime/Characters/ModelLibrary.cs'), encoding='utf-8').read(); return {m[1]: [float(m[k]) for k in (2, 3, 4)] for m in re.finditer(r'\{ "(\w+)", new Color\(([\d.]+)f, ([\d.]+)f, ([\d.]+)f', t)}
def fontes(x):                                                 # os arquivos de que a peça depende: mudou um, ela se refaz sozinha
    if 'pai' in x: return fontes(x['pai'])
    if x['como'] == 'bytes': n = x['arq'][:-6] + '_cor.png'; return [x['arq']] + [p for p in (n, x.get('tex', '')) if os.path.exists(p)]
    if x['como'] == 'fbx': return [f['arq'] for f in x['fbx']] + x['jsons'] + [d for f in x['fbx'] for d in [f['arq'][:-4] + '_cor.png'] if os.path.exists(d)]
    F = x['F']; r = [x['ficha']] + [cam(F[k]) for k in ('blend', 'fbx', 'colar_nos') if isinstance(F.get(k), str)] + [cam(t['fbx']) for t in F.get('tambem', [])] + [cam(m['tex']) for m in F.get('materiais', {}).values() if 'tex' in m] + [cam(m['cabelo']) for m in F.get('materiais', {}).values() if isinstance(m.get('cabelo'), str)]
    if 'mascaras' in F: r.append(cam(F['mascaras']['json']))
    return r


def navigation(item):
    # The same package can be reached as an outfit or as a single piece.
    parent = item.get('pai', item)
    hero = parent.get('heroi')
    owner = parent['titulo'].split(',')[0]
    group = item['grupo']
    meta = dict(categoria='Roupas' if group.startswith('Roupas:') else group)
    if 'pai' in item or hero:
        meta.update(dono=owner, conjunto=parent['id'], parte=item.get('foco', [''])[0])
        if hero:
            title = parent['titulo'].split(', ', 1)[-1]
            meta['traje'] = title[:1].upper() + title[1:]
        else:
            meta['traje'] = 'Em aprovação' if parent['como']=='ficha' else parent['titulo']
    if group == 'Cabelos':
        meta['penteado'] = FIOS.get(parent['id'], FIOS.get(hero, item['titulo'])).split(',')[0]
        meta['variacao'] = item['titulo'].split(',')[0].replace('Cabelo com chapéu', 'Chapéu') if ' com ' in item['titulo'] else 'Sem chapéu'
    elif group.startswith('Roupas:'):
        meta['tipo'] = group.split(': ',1)[1].capitalize()
    elif group == 'Plantas e pedras':
        key = parent['id'].split('_')[0]
        meta['tipo'] = {'pedra':'Pedras', 'flor':'Flores', 'ponte':'Partes de ponte', 'galho':'Madeira', 'toco':'Madeira', 'tronco':'Madeira'}.get(key,'Folhas e juncos')
        if key == 'pedra':
            meta['familia'] = re.sub(r' [0-9]+$', '', item['titulo'])
    elif group in ('Criaturas', 'Objetos', 'Esculturas e ruínas'):
        types = {
            'Animais domésticos': ('cachorro','cavalo','vaca'),
            'Criaturas voadoras': ('flamirubu','andira'),
            'Chefes': ('ipupiara','mapinguari'),
            'Outras criaturas': ('bugio','goblin','troll'),
            'Armas e equipamentos': ('cajado_arara','jura_de_guaraci','sela_boiadeiro'),
            'Frutas e oferendas': ('frutas','frutas_monte','oferenda'),
            'Objetos de cenário': ('atabaque','bau_do_heroi','jarros','tenda_trancadeira'),
            'Esculturas': ('cabeca','capivara','coruja','guardia','mao','onca'),
            'Arcos e colunas': ('arcada','arco','arcos','coluna'),
            'Construções e ruínas': ('escadaria','fachada','lajes','muralha','muro','poco','torre','torreao')
        }
        meta['tipo'] = next((name for name, ids in types.items() if parent['id'] in ids), 'Outros')
    elif group == 'Moradores':
        meta['tipo'] = 'Corpos base' if parent['id'].startswith('base_') else 'À noite' if parent['id'].endswith('_noite') else 'Moradores'
    elif group == 'Árvores':
        meta['tipo'] = 'Floridas' if 'flor' in parent else 'Outras árvores'
    return meta

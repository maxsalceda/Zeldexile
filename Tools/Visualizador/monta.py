"""Converte uma peça do catálogo no pacote que a página lê, em Builds/visualizador/pecas/<id>: malhas.bin, texturas e dados.json. Só refaz quando um dos arquivos de origem mudou. Só lê o jogo."""
import sys, hashlib, json, os, re, shutil, subprocess, threading, time
from datetime import datetime
from PIL import Image
import catalogo as C
SAI = C.RAIZ + '/Builds/visualizador/pecas'; BLENDER = os.environ.get('BLENDER', 'E:/Steam/steamapps/common/Blender/blender.exe'); FORMATO = 9; vez = threading.Lock(); Image.MAX_IMAGE_PIXELS = None
def versao(x):
    # pelo endereço, hora exata e tamanho de cada origem: só a hora em segundos deixava passar duas mudanças seguidas
    q = sorted((f, os.stat(f).st_mtime_ns, os.stat(f).st_size) for f in C.fontes(x) if os.path.exists(f)); return '%d-%s' % (FORMATO, hashlib.md5(repr(q).encode()).hexdigest()[:12])
def pacote(x): return x.get('pai', x)['id']                    # a pasta das malhas: a parte de uma roupa mora na de quem a veste
def _so(D, x):                                                 # o pacote do pai, contado como uma peça só
    if not D: return D
    D = dict(D, id=x['id'], titulo=x['titulo'], grupo=x['grupo'], foco=x['foco'], pacote=D['id'], expressoes=[], gente=False, tri=sum(m['t'] // 3 for m in D['malhas'] if m['peca'] in x['foco']))
    if not D['tri']: raise RuntimeError(f"{D['pacote']} não tem a parte {x['foco'][0]}.")
    if 'Colar' not in x['foco']: D.pop('colar', None)
    return D
def guardado(x):
    if 'pai' in x: return _so(guardado(x['pai']), x)
    try: D = json.load(open(f"{SAI}/{x['id']}/dados.json", encoding='utf-8')); return D
    except (OSError, ValueError): return None
def _textura(p, pasta, alfa):
    n = os.path.splitext(os.path.basename(p))[0]; i = Image.open(p)
    if alfa: i = i.convert('RGBA'); i.thumbnail((2048, 2048), Image.LANCZOS); n += '.png'; i.save(pasta + '/' + n, compress_level=2); return n
    i = i.convert('RGB'); m = max(i.size) <= 256; n += '.png' if m else '.jpg'; i.save(pasta + '/' + n, **({} if m else dict(quality=98, subsampling=0))); return n
def _tipo(t): return 'liso' if re.search('_(olhos|tracos|boca)_cor', t) else 'pele' if re.search('_(corpo|maos|rosto|cabeca)\\w*_cor', t) else 'pano'
def _material(x, chave, d, fichas, pal):                       # de que textura ou cor é feito um material de um modelo do jogo
    ob, slot, mat = chave.split('/', 2)
    if ob in x.get('cabelos', ()): return dict(tinta=[1, 1, 1])                                                       # a cor já vem nos pontos
    arqs = [f['arq'] for f in x.get('fbx', [])]; f = fichas.get(ob); pastas = {os.path.dirname(a) + '/' for a in arqs} | {C.PELE}
    if mat.startswith('slot_'): return dict(tinta=pal.get(mat[5:], [.7, .7, .7]))
    nomes = []
    if '_cor' in mat: nomes.append(mat[:mat.index('_cor') + 4])
    if x.get('heroi'): m = re.sub('^traje_.*', 'traje', dict(pele='corpo').get(mat, mat)); nomes.append(f"{x['heroi']}_{m}_cor")
    if f and f.get('materiais'): nomes.append(f['materiais'][min(int(slot), len(f['materiais']) - 1)].split('/')[-1])
    for a in arqs: b = os.path.basename(a)[:-4]; nomes += [f'{b}_{mat}_cor', f'{b}_{mat}', mat + '_cor', mat, b + '_cor'] if not (x.get('heroi') and len(arqs) > 1) else [b + '_cor']
    for n in nomes:
        for p in pastas:
            if n and os.path.exists(p + n + '.png'): r = dict(tex=p + n + '.png', tipo=_tipo(n) if (x.get('heroi') or x['id'].startswith('base_')) else 'pano'); return dict(r, tinta=f['tinta']) if f and f.get('tinta') and int(slot) > 0 else r
    return {k: d[k] for k in ('tex', 'tinta') if k in d} or dict(tinta=[.7, .66, .6])
def faz(x, de_novo=False):
    """devolve dados.json da peça, convertendo se for preciso"""
    if 'pai' in x: return _so(faz(x['pai'], de_novo), x)
    with vez:
        v = versao(x); velho = guardado(x)
        if velho and velho['versao'] == v and not de_novo: return velho
        fim = f"{SAI}/{x['id']}"; pasta = fim + '.novo'; shutil.rmtree(pasta, ignore_errors=True); os.makedirs(pasta); t0 = time.time(); F = x.get('F', {})
        try:
            pal = C.paleta('/Nature/' in str(x.get('arq') or x.get('fbx')) or 'World' in str(x.get('arq')))
            if x['como'] == 'bytes': import vis_bytes; vis_bytes.pacote(x, pal, C.TEX, pasta); R = json.load(open(pasta + '/cru.json', encoding='utf-8')); R['pecas'] = [dict(nome=n) for n in dict.fromkeys(m['peca'] for m in R['malhas'])]; mats = R['mats']
            else:
                rec = dict(F) if F else dict(fbx=x['fbx'], tira=x['tira'], apaga=x['apaga'], jsons=[j for j in x['jsons'] if os.path.exists(j)]); rec['arquivo'] = x['id'] if F else os.path.basename(x['fbx'][-1]['arq'])[:-4]
                if isinstance(rec.get('fbx'), str): rec['fbx'] = [dict(arq=C.cam(rec['fbx']), so=None)]
                if x.get('heroi') == 'anahi': x['cabelos'] = rec['cabelos'] = {n: C.CABELO for n in ('Anahi_Cabelo', 'Anahi_JaCabelo', 'Anahi_VqCabelo')}
                if 'armario' in x: rec['pecas'] = list(x['armario']['partes'].values())
                json.dump(rec, open(pasta + '/receita.json', 'w', encoding='utf-8'), ensure_ascii=False)
                if getattr(sys, 'frozen', False):
                    import ctypes
                    ctypes.windll.kernel32.SetDllDirectoryW(None)
                p = subprocess.run([BLENDER, '-b', '--factory-startup', '--python-exit-code', '1', '-P', C.AQUI + '/vis_exporta.py', '--', pasta + '/receita.json', pasta], capture_output=True, text=True, encoding='utf-8', errors='replace', env=dict(os.environ, OPENBLAS_NUM_THREADS='4'), creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
                if p.returncode: raise RuntimeError('o Blender não conseguiu ler a peça.\n' + (p.stdout + p.stderr)[-1500:])
                R = json.load(open(pasta + '/cru.json', encoding='utf-8')); fichas = {q['malha']: q for j in rec.get('jsons', []) for q in json.load(open(j, encoding='utf-8')).get('pecas', [])}
                mats = {k: _material(x, k, d, fichas, pal) if not F else d for k, d in R['mats'].items()}; mats.update({k: dict(d, tex=C.cam(d['tex'])) if 'tex' in d else {q: w for q, w in d.items() if q != 'cabelo'} for k, d in F.get('materiais', {}).items()})
            if not R['malhas']: raise RuntimeError('a peça não tem nenhuma malha.')
            feitas = {}; M = {}
            for k in dict.fromkeys(m['material'] for m in R['malhas']):
                d = mats[k]; o = M[k] = dict(tinta=d.get('tinta', [1, 1, 1]), tipo=d.get('tipo', 'pano'))
                if d.get('tex'): q = (d['tex'], o['tipo'] == 'folha'); feitas[q] = feitas.get(q) or _textura(q[0], pasta, q[1]); o['tex'] = feitas[q]
            org = max([os.path.getmtime(f) for f in C.fontes(x) if os.path.exists(f)] or [time.time()]); com = {m['peca'] for m in R['malhas']}
            D = dict(id=x['id'], titulo=x['titulo'], grupo=x['grupo'], versao=v, vez=str(time.time_ns()), feito=datetime.fromtimestamp(org).strftime('%d/%m/%Y, %H:%M'), tri=R['tri'], bones=R.get('bones', []), malhas=R['malhas'], materiais=M, pecas=[dict(nome=p['nome'], fixo=bool(p.get('fixo')), apagada=bool(p.get('apagada'))) for p in R['pecas'] if p['nome'] in com], expressoes=list(F.get('expressoes', {})), gente=bool(F.get('expressoes') or x.get('heroi') or x['grupo'] == 'Moradores'))
            if 'armario' in x:
                D['armario'] = x['armario']
                for part in D['pecas']:
                    part['apagada'] = part['nome'] not in x['armario']['trajes'][x['heroi']]
            if 'colar' in F.get('mexe', {}): D['colar'] = json.load(open(C.cam(F['colar_nos']), encoding='utf-8'))
            json.dump(D, open(pasta + '/dados.json', 'w', encoding='utf-8'), ensure_ascii=False)
            for f in ('cru.json', 'receita.json'): os.path.exists(pasta + '/' + f) and os.remove(pasta + '/' + f)
            shutil.rmtree(fim, ignore_errors=True); os.replace(pasta, fim); print('[vis] %s: %d triângulos, %.1f MB, %.1f s' % (x['id'], D['tri'], os.path.getsize(fim + '/malhas.bin') / 1e6, time.time() - t0), flush=True); return D
        except Exception: shutil.rmtree(pasta, ignore_errors=True); raise

def face_shader():
    # Reuse the same procedural face as the game, adapting HLSL names to GLSL ES.
    source = open(C.JOGO + '/Resources/Shaders/KayaFace.cginc', encoding='utf-8').read()
    source = re.sub(r'\bfloat([234])\b', r'vec\1', source)
    source = re.sub(r'\bopen\b', 'opening', source)
    return """#define UNITY_COLORSPACE_GAMMA 1
#define atan2 atan
#define ddx dFdx
#define ddy dFdy
#define lerp mix
#define frac fract
float saturate(float a){return clamp(a,0.,1.);}
""" + source + '\n'

def head_shader():
    source = open(C.JOGO + '/Resources/Shaders/HeroHead.cginc', encoding='utf-8').read()
    source = re.sub(r'^float4 _Zx', 'uniform float4 _Zx', source, flags=re.M)
    return re.sub(r'\bfloat([234])\b', r'vec\1', source).replace('lerp(', 'mix(').replace('return 0.0;', 'return vec3(0.0);')

def pagina():
    html = open(C.AQUI + '/pagina.html', encoding='utf-8').read()
    html = html.replace('/*HERO_HEAD*/', head_shader())
    html = html.replace('/*NAV*/', open(C.AQUI + '/interface.js', encoding='utf-8').read())
    html = html.replace('/*STYLE*/', open(C.AQUI + '/interface.css', encoding='utf-8').read())
    return html.replace('/*KAYA_FACE*/', face_shader()).replace('/*RIG*/', '\n'.join(open(C.AQUI + '/' + name + '.js', encoding='utf-8').read()
                                            for name in ('rig', 'cabelo', 'esboco', 'animacoes', 'edicao', 'mover', 'historico')))

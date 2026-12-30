"""Os pedidos que o dono marca no Visualizador, um arquivo por peça em Tools/Visualizador/pedidos.

python Tools/Visualizador/pedidos.py                                          mostra os pedidos em aberto
python Tools/Visualizador/pedidos.py --todos                                  mostra também os atendidos
python Tools/Visualizador/pedidos.py --feito luzia 1 3 --resposta "texto"     marca o 1 e o 3 como atendidos; ele lê a resposta na página ("geral" serve no lugar do número)"""
import json, os, sys, threading
from datetime import datetime
PASTA = os.environ.get('EXZEL_VIS_DIR', os.path.dirname(os.path.abspath(__file__))).replace('\\', '/') + '/pedidos'; trava = threading.Lock(); agora = lambda: datetime.now().strftime('%d/%m/%Y, %H:%M')
def le(id_):
    try: return json.load(open(f'{PASTA}/{id_}.json', encoding='utf-8'))
    except (OSError, ValueError): return dict(pontos=[], geral=dict(t=''))
def grava(id_, d):
    os.makedirs(PASTA, exist_ok=True); p = f'{PASTA}/{id_}.json'
    if not d.get('esbocos') and not d['pontos'] and not d['geral'].get('t'): os.path.exists(p) and os.remove(p); return
    open(p + '.novo', 'w', encoding='utf-8', newline='\n').write(json.dumps(d, ensure_ascii=False, indent=1)); os.replace(p + '.novo', p)
def junta(id_, novo):                                          # o que a página manda: o texto é dele; estado e resposta são de quem atende. Texto mudado volta a ficar em aberto
    with trava:
        v = le(id_); antes = {q['id']: q for q in v['pontos']}; num = lambda l: [float(a) for a in l][:3]
        def um(q, a, extra): t = str(q.get('t', ''))[:4000]; r = dict(extra, t=t, estado='aberto', quando=agora()); return dict(a, **extra) if a and a.get('t') == t and not q.get('reabre') else r
        d = dict(pontos=[um(q, antes.get(str(q['id'])), dict(id=str(q['id'])[:40], peca=str(q['peca'])[:80], p=num(q['p']), n=num(q['n']), versao=str(q.get('versao', ''))[:40])) for q in novo.get('pontos', [])[:200]], geral=um(novo.get('geral', {}), v['geral'], {}))
        if v.get('esbocos'): d['esbocos'] = v['esbocos']
        grava(id_, d); return d
def imagem(ref):
    import re
    if not re.fullmatch('[0-9a-f]{32}', ref): raise ValueError('Identificador de esboço inválido.')
    return f'{PASTA}/esbocos/{ref}.png'

def anexa(id_, payload):
    import base64, io, uuid
    from PIL import Image
    with Image.open(io.BytesIO(base64.b64decode(payload['png'], validate=True)), formats=['PNG']) as im:
        if max(im.size) > 4096 or im.width * im.height > 8_000_000: raise ValueError('Esboço grande demais.')
        ref = uuid.uuid4().hex
        path = imagem(ref)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        im.convert('RGB').save(path)
    item = dict(id=ref, t=str(payload.get('texto', '')).strip()[:4000] or 'Veja o esboço em anexo.',
                versao=str(payload.get('versao', ''))[:80], estado='aberto', quando=agora())
    with trava:
        data = le(id_)
        data.setdefault('esbocos', []).append(item)
        grava(id_, data)
    return data['esbocos']

if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8'); a = sys.argv[1:]
    if '--feito' in a:
        i = a.index('--feito'); r = a[a.index('--resposta') + 1] if '--resposta' in a else ''; quem = a[i + 1]; ns = [n for n in a[i + 2:] if n.isdigit() or n == 'geral' or (n.startswith('e') and n[1:].isdigit())]; d = le(quem)
        for n in ns: (d['geral'] if n == 'geral' else d['esbocos'][int(n[1:])-1] if n.startswith('e') else d['pontos'][int(n) - 1]).update(estado='feito', resposta=r, respondido=agora())
        grava(quem, d); print('marcados:', quem, *ns); sys.exit()
    ha = False; import catalogo as C; L = C.lista()
    for f in sorted(os.listdir(PASTA)) if os.path.isdir(PASTA) else []:
        if not f.endswith('.json'): continue
        d = le(f[:-5]); l = [(str(i + 1), q) for i, q in enumerate(d['pontos'])] + [('geral', d['geral'])]; l = [(i, q) for i, q in l if q.get('t') and ('--todos' in a or q.get('estado') != 'feito')]
        for i, e in enumerate(d.get('esbocos', []), 1):
            if '--todos' in a or e.get('estado') != 'feito':
                l.append((f'e{i}', dict(e, peca='Esboço', t=e['t'] + '\n     Imagem: ' + imagem(e['id']))))
        if l: ha = True; x = L.get(f[:-5], {}); print('\n%s: %s%s' % (f[:-5], x.get('titulo', 'saiu da lista'), ', em ' + x['pai']['id'] if 'pai' in x else ''))
        for i, q in l: print('  %s. %s%s: %s%s' % (i, q.get('peca', 'Pedido geral'), ' [%s]' % ', '.join('%.3f' % v for v in q['p']) if 'p' in q else '', q['t'], '' if q.get('estado') != 'feito' else '  (feito: %s)' % q.get('resposta', '')))
    if not ha: print('nenhum pedido em aberto')

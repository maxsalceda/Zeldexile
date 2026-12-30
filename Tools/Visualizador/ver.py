"""Faz de uma peça do Visualizador uma página avulsa, um arquivo só e sem internet, para o dono abrir em outro aparelho.

python Tools/Visualizador/ver.py luzia     grava Builds/visualizador/luzia.html

No computador dele não é preciso: Visualizador.cmd abre tudo."""
import base64, json, os, sys, zlib
import catalogo as C, monta
x = C.lista().get(sys.argv[1]) if len(sys.argv) > 1 else None
if not x: sys.exit('Peças: ' + ', '.join(C.lista()))
D = monta.faz(x); pasta = f"{monta.SAI}/{monta.pacote(x)}"; le = lambda n: open(pasta + '/' + n, 'rb').read()
for m in D['materiais'].values():
    if m.get('tex'): m['tex'] = 'data:image/%s;base64,' % ('png' if m['tex'].endswith('png') else 'jpeg') + base64.b64encode(le(m['tex'])).decode()
z = zlib.compressobj(9, zlib.DEFLATED, -15); pac = base64.b64encode(z.compress(le('malhas.bin')) + z.flush()).decode(); fim = f"{C.RAIZ}/Builds/visualizador/{x['id']}.html"
h = open(C.AQUI + '/pagina.html', encoding='utf-8').read().replace('__TITULO__', D['titulo']).replace('__DADOS__', json.dumps(D, ensure_ascii=False).replace('</', '<\\/')).replace('__PACOTE__', pac)
open(fim, 'w', encoding='utf-8', newline='\n').write(h); print('[vis] %s, %.1f MB' % (fim, len(h) / 1e6))

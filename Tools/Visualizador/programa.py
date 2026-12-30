"""O Visualizador do Exzel: uma janela só para ver qualquer personagem ou objeto do projeto em 3D e pedir mudanças. Abra com Visualizador.cmd, na raiz do projeto.

Atende só este computador (127.0.0.1) e só lê o jogo. Grava em dois lugares: as peças convertidas em Builds/visualizador/pecas e os pedidos em Tools/Visualizador/pedidos. Fecha sozinho 30 minutos depois da última janela."""
import json, os, subprocess, sys, threading, time, urllib.parse, urllib.request, webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
AQUI = os.path.dirname(os.path.abspath(__file__)).replace('\\', '/'); sys.path.insert(0, AQUI); os.makedirs(AQUI + '/../../Builds/visualizador', exist_ok=True)
PORTA = 8791; URL = f'http://127.0.0.1:{PORTA}/'; ARQS = ('programa.py', 'catalogo.py', 'monta.py', 'pedidos.py', 'vis_bytes.py'); MARCA = 'exzel-visualizador %d' % max(int(os.path.getmtime(AQUI + '/' + f)) for f in ARQS)
if sys.stdout is None or '--janela' in sys.argv: sys.stdout = sys.stderr = open(AQUI + '/../../Builds/visualizador/programa.log', 'a', encoding='utf-8', buffering=1)
def pede(c, corpo=None): return urllib.request.urlopen(urllib.request.Request(URL + c, corpo, {'X-Exzel': '1'}), timeout=3).read().decode()
def janela():
    for p in ('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Google/Chrome/Application/chrome.exe'):
        if os.path.exists(p): subprocess.Popen([p, '--app=' + URL, '--window-size=1560,960']); return
    webbrowser.open(URL)
class Atende(BaseHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'; ultimo = time.time()
    def log_message(s, *a): pass
    def manda(s, b, tipo='application/json; charset=utf-8', cod=200, guarda=False):
        if not isinstance(b, bytes): b = json.dumps(b, ensure_ascii=False).encode()
        s.send_response(cod); [s.send_header(k, v) for k, v in (('Content-Type', tipo), ('Content-Length', str(len(b))), ('Cache-Control', 'max-age=31536000, immutable' if guarda else 'no-store'), ('X-Content-Type-Options', 'nosniff'))]; s.end_headers(); s.wfile.write(b)
    def certo(s): Atende.ultimo = time.time(); ok = s.headers.get('Host', '') in (f'127.0.0.1:{PORTA}', f'localhost:{PORTA}'); ok or s.manda(dict(erro='endereço recusado'), cod=403); return ok
    def do_GET(s):
        if not s.certo(): return
        import catalogo as C, monta, pedidos
        u = urllib.parse.urlparse(s.path); q = {k: v[0] for k, v in urllib.parse.parse_qs(u.query).items()}
        try:
            if u.path == '/': return s.manda(open(AQUI + '/pagina.html', encoding='utf-8').read().replace('__TITULO__', 'Exzel').replace('__DADOS__', '').replace('__PACOTE__', '').encode(), 'text/html; charset=utf-8')
            if u.path == '/marca': return s.manda(MARCA.encode(), 'text/plain')
            L = C.lista()
            if u.path == '/lista': return s.manda(dict(grupos=C.GRUPOS, pecas=[dict(id=x['id'], titulo=x['titulo'], grupo=x['grupo'], pedidos=sum(1 for p in (lambda d: d['pontos'] + [d['geral']])(pedidos.le(x['id'])) if p.get('t') and p.get('estado') != 'feito') if os.path.exists(f"{pedidos.PASTA}/{x['id']}.json") else 0) for x in L.values()]))
            x = L.get(q.get('peca', ''))
            if not x: return s.manda(dict(erro='Não achei essa peça.'), cod=404)
            if u.path == '/estado': fs = [os.path.getmtime(f) for f in C.fontes(x) if os.path.exists(f)]; return s.manda(dict(versao=monta.versao(x), calma=time.time() - max(fs or [0]) > 4, pedidos=pedidos.le(x['id'])))
            if u.path == '/pronta': D = monta.guardado(x); return s.manda(dict(pronta=bool(D and D['versao'] == monta.versao(x))))
            if u.path == '/dados':
                try: D = monta.faz(x)
                except Exception as e: print(x['id'], e); D = monta.guardado(x); return s.manda(dict(erro=str(e)), cod=500) if not D else s.manda(dict(D, aviso='A versão nova não abriu; esta é a anterior.'))
                return s.manda(D)
            if u.path == '/arquivo':
                n = os.path.basename(q.get('nome', '')); p = f"{monta.SAI}/{monta.pacote(x)}/{n}"
                if n and os.path.isfile(p): return s.manda(open(p, 'rb').read(), {'png': 'image/png', 'jpg': 'image/jpeg'}.get(n[-3:], 'application/octet-stream'), guarda=True)
            s.manda(dict(erro='nada aqui'), cod=404)
        except (BrokenPipeError, ConnectionError): pass
        except Exception as e: print('erro', s.path, repr(e)); s.manda(dict(erro=str(e)), cod=500)
    def do_POST(s):
        n = int(s.headers.get('Content-Length') or 0); b = s.rfile.read(min(n, 2_000_000))
        if not s.certo(): return
        if s.headers.get('X-Exzel') != '1' or n > 2_000_000: return s.manda(dict(erro='recusado'), cod=403)      # outra página do navegador não consegue mandar este cabeçalho
        import catalogo as C, pedidos
        u = urllib.parse.urlparse(s.path); q = {k: v[0] for k, v in urllib.parse.parse_qs(u.query).items()}
        if u.path == '/sair': s.manda(dict(ok=True)); threading.Thread(target=s.server.shutdown).start(); return
        if u.path == '/pedidos' and q.get('peca') in C.lista():
            try: return s.manda(pedidos.junta(q['peca'], json.loads(b)))
            except (ValueError, KeyError, TypeError) as e: return s.manda(dict(erro=repr(e)), cod=400)
        s.manda(dict(erro='nada aqui'), cod=404)
if __name__ == '__main__':
    try: marca = pede('marca')
    except OSError: marca = ''
    if marca == MARCA: '--fundo' in sys.argv or janela(); sys.exit()
    if marca.startswith('exzel-visualizador'): pede('sair', b''); time.sleep(1.2)                                         # ficou aberto um programa mais velho
    class Um(ThreadingHTTPServer): daemon_threads = True; allow_reuse_address = False
    srv = Um(('127.0.0.1', PORTA), Atende); print('Visualizador em', URL)
    def vigia():
        while time.time() - Atende.ultimo < 1800: time.sleep(30)
        srv.shutdown()
    threading.Thread(target=vigia, daemon=True).start(); '--fundo' in sys.argv or threading.Timer(.4, janela).start(); srv.serve_forever()

"""Janela Windows do mesmo Visualizador servido por programa.py."""
import argparse
import json
import os
from pathlib import Path
import shutil
import sys
import threading
import traceback
from http.server import ThreadingHTTPServer

HOME = Path(os.environ['LOCALAPPDATA']) / 'Exzel' / 'Visualizador'
CONFIG = HOME / 'config.json'


def valid(root):
    return all((root / f).is_file() for f in (
        'Tools/Visualizador/vis_exporta.py', 'Tools/Visualizador/pagina.html',
        'Tools/Visualizador/interface.js', 'Zeldexile/Assets/Zeldexile/Resources/Shaders/HeroHead.cginc',
        'Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/anahi.fbx'))


def configure(args):
    from tkinter import filedialog, messagebox
    try:
        config = json.loads(CONFIG.read_text('utf8'))
        if not isinstance(config, dict): config = {}
    except (OSError, ValueError):
        config = {}
    root = Path(args.projeto or config.get('projeto') or '.').resolve()
    ask = args.escolher or not (args.projeto or config.get('projeto'))
    while ask or not valid(root):
        if not ask:
            messagebox.showwarning('Projeto do Exzel', 'Selecione a raiz que contém as pastas Tools e Zeldexile.')
        selected = filedialog.askdirectory(title='Escolha a pasta do projeto Exzel (Tools e Zeldexile)',
                                           initialdir=str(root if root.is_dir() else Path.home()), mustexist=True)
        if not selected: return
        root, ask = Path(selected), False
    candidates = [os.getenv('BLENDER'), config.get('blender'), shutil.which('blender'),
                  'E:/Steam/steamapps/common/Blender/blender.exe']
    for key in ('ProgramFiles', 'ProgramFiles(x86)'):
        folder = Path(os.environ.get(key, 'C:/Program Files'))
        candidates.extend([folder / 'Blender Foundation/Blender 3.6/blender.exe',
                           folder / 'Steam/steamapps/common/Blender/blender.exe'])
    blender = next((Path(f) for f in candidates if f and Path(f).is_file()), None)
    if not blender or args.blender:
        selected = filedialog.askopenfilename(title='Localize o Blender 3.6 para converter modelos',
                                               filetypes=[('Blender', 'blender.exe')])
        if not selected: return
        blender = Path(selected)
    config = dict(projeto=str(root), blender=str(blender))
    tmp = CONFIG.with_suffix('.tmp')
    tmp.write_text(json.dumps(config, ensure_ascii=False), encoding='utf8')
    tmp.replace(CONFIG)
    os.environ['EXZEL_VIS_DIR'] = (root / 'Tools/Visualizador').as_posix()
    os.environ['BLENDER'] = str(blender)
    return root


def main():
    import ctypes
    ctypes.windll.shell32.SetCurrentProcessExplicitAppUserModelID('Exzel.Editor')
    parser = argparse.ArgumentParser()
    parser.add_argument('--projeto')
    parser.add_argument('--escolher', action='store_true')
    parser.add_argument('--blender', action='store_true')
    parser.add_argument('--teste', action='store_true')
    args = parser.parse_args()
    root = configure(args)
    if not root: return
    import programa
    import webview
    # Porta própria para não interromper a sessão do navegador.
    class DesktopServer(ThreadingHTTPServer):
        allow_reuse_address = False
    try:
        server = DesktopServer(('127.0.0.1', 8792), programa.Atende)
    except OSError:
        server = DesktopServer(('127.0.0.1', 0), programa.Atende)
    programa.PORTA = server.server_port
    url = f'http://127.0.0.1:{server.server_port}/'
    threading.Thread(target=server.serve_forever, daemon=True).start()
    print(root, url, flush=True)
    window = webview.create_window('Exzel Editor', url + ('?peca=anahi' if args.teste else ''),
                                   width=1480, height=900, min_size=(850, 580), maximized=not args.teste)
    def test():
        import time
        try:
            for _ in range(120):
                if window.evaluate_js("!!window.zx && !!document.querySelector('aside.ready')"):
                    window.evaluate_js("document.getElementById('tool-animation').click()")
                    for _ in range(30):
                        if window.evaluate_js("document.getElementById('clipList').length"): break
                        time.sleep(.25)
                    window.evaluate_js("document.getElementById('clipList').value='anahi_andar';document.getElementById('clipList').dispatchEvent(new Event('change'));void 0")
                    for _ in range(80):
                        if window.evaluate_js("!document.getElementById('transport').hidden"): break
                        time.sleep(.25)
                    window.evaluate_js("document.getElementById('prevFrame').click();document.getElementById('clipEdit').click();void 0")
                    print('Edição pausada', window.evaluate_js("!document.getElementById('clipEditor').hidden && document.getElementById('clipBone').length > 0"), flush=True)
                    history_test = window.evaluate_js('''(() => {
                        const el = id => document.getElementById(id);
                        const input = el('clipX');
                        input.value = '12';
                        input.dispatchEvent(new Event('input'));
                        el('undoRig').click();
                        const undone = el('clipSave').disabled;
                        el('redoRig').click();
                        const redone = !el('clipSave').disabled;
                        el('undoRig').click();
                        return undone && redone && el('clipSave').disabled;
                    })()''')
                    print('Histórico do quadro', history_test, flush=True)
                    print('WebView', window.evaluate_js("[zx.D.id,document.getElementById('clipList').length,document.getElementById('clipStatus').textContent]"), flush=True)
                    return
                time.sleep(1)
            print('Falhou', window.evaluate_js("document.getElementById('erro').textContent"), flush=True)
        finally:
            window.destroy()
    try:
        webview.start(test if args.teste else None, gui='edgechromium', private_mode=False,
                      storage_path=str(HOME / ('WebViewTest' if args.teste else 'WebView')))
    finally:
        server.shutdown()
        server.server_close()


if __name__ == '__main__':
    HOME.mkdir(parents=True, exist_ok=True)
    sys.stdout = sys.stderr = open(HOME / 'desktop.log', 'a', encoding='utf8', buffering=1)
    try:
        main()
    except Exception as exc:
        traceback.print_exc()
        from tkinter import messagebox
        messagebox.showerror('Exzel Editor', f'{exc}\nDetalhes em {HOME / "desktop.log"}')
        sys.exit(1)

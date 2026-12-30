"""Catálogo de movimentos e cache das amostras, sem alterar o jogo."""
import ctypes
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import threading
import catalogo as C
import monta

ROOT = Path(C.PELE)
CACHE = Path(monta.SAI).parent / 'clipes'
SCRIPT = Path(C.AQUI) / 'vis_clipes.py'
NPC = ROOT / 'Moradores/clipes_moradores.fbx'
LOCK = threading.Lock()


def sources(item):
    if item.get('heroi'):
        prefixes = ('heroi_', 'anahi_') if item['heroi']=='anahi' else ('heroi_',)
    elif item['grupo']=='Moradores':
        return [NPC] if NPC.is_file() else []
    elif item['grupo']=='Criaturas':
        prefixes = (item['id']+'_',)
    else:
        return []
    return sorted(p for p in (ROOT/'Animacoes').glob('*.fbx') if p.stem.startswith(prefixes))


def folder(path):
    return CACHE / path.stem / ('%x-%x' % (path.stat().st_mtime_ns, SCRIPT.stat().st_mtime_ns))


def prepare(paths):
    with LOCK:
        pending = []
        for path in paths:
            dest = folder(path)
            if (dest/'index.json').is_file(): continue
            dest.mkdir(parents=True,exist_ok=True)
            (dest/'source.json').write_text(json.dumps(str(path)),encoding='utf8')
            pending.append(str(dest))
        if not pending: return
        if getattr(sys,'frozen',False): ctypes.windll.kernel32.SetDllDirectoryW(None)
        result = subprocess.run([monta.BLENDER,'-b','--factory-startup','--python-exit-code','1','-P',str(SCRIPT),'--',*pending],
                                capture_output=True, text=True, errors='replace', creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        if result.returncode:
            raise RuntimeError('Falha ao ler animação no Blender. '+(result.stdout+result.stderr)[-600:])


def index(path):
    prepare([path])
    return json.loads((folder(path)/'index.json').read_text(encoding='utf8'))


def listing(item):
    paths = sources(item)
    if paths == [NPC]: return list(index(NPC)['clips'])
    return [p.stem for p in paths]


def read(item,key):
    path = next((p for p in sources(item) if p==NPC or p.stem==key),None)
    if not path: raise ValueError('Clipe incompatível com o personagem.')
    info = index(path)
    clip = info.pop('clips')[key]
    header = json.dumps(dict(info, originalHash=hashlib.sha256(path.read_bytes()).hexdigest(), **clip)).encode()
    return header + b' ' * (3-len(header)%4) + bytes([10]) + (folder(path)/clip['file']).read_bytes()


if __name__=='__main__':
    paths = [NPC, *sorted((ROOT/'Animacoes').glob('*.fbx'))]
    for i in range(0,len(paths),12):
        prepare(paths[i:i+12])
        print('Preparados', min(i+12,len(paths)), '/',len(paths),flush=True)

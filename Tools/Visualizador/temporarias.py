"""FBX para revisão local. Apenas a CLI pode promover ou descartar uma versão."""
from datetime import datetime
from pathlib import Path
import argparse
import hashlib
import json
import math
import os
import shutil
import sqlite3
from contextlib import closing
import subprocess
import tempfile
import clipes as clips

ROOT = Path(clips.C.RAIZ)
PASTA = ROOT / 'Anim_Temp-EXZELEDIT'


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def origin(item, key):
    for path in clips.sources(item):
        if path == clips.NPC or path.stem == key:
            if key in clips.index(path)['clips']:
                return path
    raise ValueError('Clipe incompatível.')


def pending(actor=None, key=None):
    for path in sorted(PASTA.glob('EDIT_*.json'), reverse=True):
        try:
            job = json.loads(path.read_text('utf8'))
            if actor and (job['actor'] != actor or job['key'] != key): continue
            if path.with_suffix('.fbx').is_file():
                yield dict(job, file=path.with_suffix('.fbx').name)
        except (ValueError, KeyError, OSError, TypeError):
            continue


def save(item, data):
    key = data['key']
    path = origin(item,key)
    info = clips.index(path)
    frames = info['clips'][key]['frames']
    sha = digest(path)
    if sha != data['originalHash']:
        raise ValueError('A animação original mudou. Reabra o editor.')
    edits = data['edits']
    if not isinstance(edits,list) or not edits: raise ValueError('Nenhuma correção.')
    seen = set()
    for edit in edits:
        frame, name = edit['frame'], edit['source']
        if type(frame)!=int or not 1<=frame<=frames or name not in info['names'] or (frame,name) in seen:
            raise ValueError('Quadro ou osso inválido.')
        seen.add((frame,name))
        for field in ('offset','translation'): edit.setdefault(field,[0,0,0])
        for field,n,limit in [('offset',3,10000),('translation',3,10000),('angles',3,1e6),('rotation',9,1.001)]:
            v = edit[field]
            if not isinstance(v,list) or len(v)!=n or not all(type(x) in (int,float) and math.isfinite(x) and abs(x)<=limit for x in v):
                raise ValueError('Giro inválido.')
    now = datetime.now()
    job = dict(key=key, actor=item['id'], frames=frames, edits=edits, created=now.isoformat(),
               original=path.relative_to(ROOT).as_posix(), originalHash=sha)
    PASTA.mkdir(exist_ok=True)
    if PASTA.resolve()!=ROOT.resolve()/PASTA.name: raise ValueError('Pasta de revisão redirecionada.')
    with tempfile.TemporaryDirectory(dir=PASTA) as stage:
        recipe = Path(stage)/'job.json'
        output = Path(stage)/path.name
        recipe.write_text(json.dumps(job),encoding='utf8')
        if getattr(clips.sys,'frozen',False): clips.ctypes.windll.kernel32.SetDllDirectoryW(None)
        run = subprocess.run([clips.monta.BLENDER,'-b','--factory-startup','--python-exit-code','1',
                              '-P',str(Path(clips.C.AQUI)/'vis_edita.py'),'--',str(path),str(output),str(recipe)],
                             capture_output=True,text=True,errors='replace',creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        if run.returncode or not output.is_file():
            raise ValueError('Falha ao validar FBX. '+(run.stdout+run.stderr)[-500:])
        if digest(path)!=sha: raise ValueError('O original mudou durante a gravação.')
        job['editedHash'] = digest(output)
        base = now.strftime('EDIT_%Y%m%d_%H%M_') + key
        if Path(base).name!=base: raise ValueError('Nome inválido.')
        # Contador por clipe, inclusive após aprovação ou descarte, compartilhado entre janelas.
        with closing(sqlite3.connect(PASTA/'.versoes.sqlite')) as db, db:
            db.execute('BEGIN IMMEDIATE')
            db.execute('CREATE TABLE IF NOT EXISTS versoes (nome TEXT PRIMARY KEY, numero INTEGER)')
            row = db.execute('SELECT numero FROM versoes WHERE nome=?',(key,)).fetchone()
            i = 1 + (row[0] if row else max((j.get('version',1) for j in pending() if j['key']==key),default=0))
            while True:
                out = PASTA/(base+f'_v{i:02}.fbx')
                meta = out.with_suffix('.json')
                if not meta.exists() and not out.exists(): break
                i+=1
            db.execute('INSERT OR REPLACE INTO versoes VALUES (?,?)',(key,i))
            job['version']=i
            recipe.write_text(json.dumps(job,ensure_ascii=False,indent=2),encoding='utf8')
            os.rename(output,out)
            try:
                os.rename(recipe,meta)
            except Exception:
                out.unlink()
                raise
    return dict(file=out.name)


def review(action, filename):
    if action not in ('aprovar','reprovar') or not filename or Path(filename).name!=filename:
        raise ValueError('Informe o nome exato do FBX.')
    job = next((x for x in pending() if x['file']==filename),None)
    if not job: raise ValueError('Versão não encontrada.')
    out = PASTA/filename
    meta = out.with_suffix('.json')
    if any(p.resolve()!=ROOT.resolve()/PASTA.name/p.name for p in (out,meta)) or digest(out)!=job['editedHash']:
        raise ValueError('A versão mudou. Confira os arquivos.')
    if action=='aprovar':
        path = origin(clips.C.lista()[job['actor']],job['key'])
        if path.relative_to(ROOT).as_posix()!=job['original'] or digest(path)!=job['originalHash']:
            raise ValueError('O original mudou. Revise novamente antes de substituir.')
        backup = clips.CACHE.parent/'originais'/out.stem
        backup.mkdir(parents=True,exist_ok=True)
        shutil.copy2(path,backup/path.name)
        os.replace(out,path)
        print('Substituído',path,'— confira a receita, gere o build e valide as capturas.')
    else:
        out.unlink()
    meta.unlink()


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('acao',choices=['listar','aprovar','reprovar'])
    parser.add_argument('arquivo',nargs='?')
    args=parser.parse_args()
    if args.acao=='listar':
        for job in pending():
            print(job['file'],job['actor'],job['original'],sorted({e['frame'] for e in job['edits']}))
    else:
        review(args.acao,args.arquivo)

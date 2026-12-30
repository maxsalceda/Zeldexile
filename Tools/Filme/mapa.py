"""Escreve a lista de planos a partir dos tempos, das variantes e das falas."""
import csv, json, re
from pathlib import Path

R = Path(__file__).resolve().parents[2]/'Art/Filme/roteiro'

def mapa():
    def tempo(seg):
        total=round(seg*24)
        return f'{total//1440:02}:{total//24%60:02}:{total%24:02}'
    cenas=re.findall(r'^### (\d\d · .*?) · (\d\d):(\d\d)–',(R/'Roteiro-de-gravacao.md').read_text(encoding='utf8'),re.M)
    assert len(cenas)==14
    dados=[s.split() for s in (R/'cortes.txt').read_text(encoding='utf8').splitlines() if s.strip() and not s.startswith('#')]
    alt={p:f'kaya/{i+1:02}.png · {j+1}' for i,row in enumerate(json.loads((R/'kaya.json').read_text())) for j,p in enumerate(row)}
    with (R/'falas.csv').open(encoding='utf-8-sig') as f:
        falas=list(csv.DictReader(f))
    with (R/'Mapa-de-montagem.csv').open('w',encoding='utf-8-sig',newline='') as f:
        tabela=csv.writer(f)
        tabela.writerow(['Plano','Cena','Entrada mm:ss:quadro','Saída mm:ss:quadro','Código','Anahí','Kaya','Fusão em quadros','Falas no plano'])
        for n,((s,p,*fx),(e,*_)) in enumerate(zip(dados,dados[1:]),1):
            s,e=float(s),float(e)
            cena=next(titulo for titulo,m,ss in reversed(cenas) if int(m)*60+int(ss)<=s)
            linhas=' '.join(f['id'].zfill(3) for f in falas if float(f['inicio'])<e and float(f['fim'])>s)
            if '@' in p:
                a=b=p.replace('@','.mp4 · ')+' s'
            else:
                z=int(p)
                a=f'{z//100:02}.png · {z%100}'
                b=alt.get(z,a)
            tabela.writerow([n,cena,tempo(s),tempo(e),p,a,b,fx[0] if fx else 0,linhas])

if __name__=='__main__':
    mapa()

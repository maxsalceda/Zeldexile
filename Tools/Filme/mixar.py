"""Montagem não destrutiva das falas do curta. Toda a voz vem das tomadas ou das regravações."""
import csv, json, subprocess as sp, wave, sys
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from imageio_ffmpeg import get_ffmpeg_exe

RAIZ=Path(__file__).resolve().parents[2]
ART=RAIZ/'Art/Filme'
SOM=ART/'vozes'
HZ=48000
FF=get_ffmpeg_exe()
PROPRIAS={32,35,39,41,46,52,54,56,62}
# Trechos escolhidos na primeira sessão. Segundos relativos ao WAV de cada papel.
PRIMEIRA={
    9:(14.85,17.97),11:(20.14,23.53),16:(14.88,18.89),18:(19.93,22.44),
    19:(23.50,27.34),25:(34.78,36.91),28:(7.54,9.76),29:(12.726,16.58),
    33:(22.423,23.60),35:(65.17,67.93),40:(25.327,25.99),42:(28.28,29.30),
    45:(38.34,40.0),47:(41.04,42.31),49:(55.47,59.96),50:(44.85,47.52),
    51:(51.02,55.94),53:(56.99,57.635),55:(61.59,66.70),56:(12.39,14.98),
    59:(.16,3.50),61:(4.49,7.32),36:(.4,3.94)}
# Ajustes da altura e do ritmo para atenuar variação de timbre entre tomadas.
ALTURA={1:.755,4:.94,6:.87,7:.91,9:.98,11:.98,49:.97,
        8:1.05,10:1.05,23:.89,24:.91,25:1.,26:.70,27:.90,30:.98,31:.68,32:.89,34:1.06,
        35:.98,37:1.16,42:.87,43:.84,44:.70,45:.88,47:.9,50:.94,51:.91,
        52:.96,54:.98,57:.72,59:.94,63:.90,64:.88}
RITMO={9:.85,11:.93,28:.98,29:.86,33:.80,40:.84,42:.81,45:.86,49:1.13,
       50:.85,51:.86,53:.8,55:.91,35:.90}
BASE={1:-20,4:-21,6:-20,20:-19,22:-20,23:-21,32:-20,36:-16,37:-17,46:-16,
      47:-17,49:-20,51:-19,53:-21,55:-19,56:-20,57:-21,62:-20,63:-20,64:-21}

def regravacao(hero,i):
    for key in ([hero,'anahi'] if hero=='kaya' and i not in PROPRIAS else [hero]):
        for base in (SOM,ART,RAIZ):
            p=base/f'retakes/{key}/{i:03}.wav'
            if p.is_file():return p
    return None

def tratar(p,ini,fim,pitch,tempo):
    timbre=pitch
    filtros=['highpass=f=72','lowpass=f=15100']
    if abs(timbre-1)>.001:
        filtros+=['aresample=48000',f'asetrate={round(HZ*timbre)}','aresample=48000']
    if abs(tempo/timbre-1)>.002:
        filtros+=[f'atempo={tempo/timbre:.5f}']
    cmd=[FF,'-loglevel','error','-threads','1']
    if fim:cmd+=['-ss',str(ini),'-t',str(fim-ini)]
    cmd+=['-i',str(p),'-af',','.join(filtros),'-ar',str(HZ),'-ac','1','-f','f32le','-']
    return np.frombuffer(sp.check_output(cmd),'<f4').copy()

def editar(f,hero,origem):
    i=int(f['id'])
    a=float(f['inicio'])
    b=float(f['fim'])
    p=regravacao(hero,i)
    if p:
        x=tratar(p,0,0,1.,1.)
        origem_txt='regravada'
    elif i not in origem or (hero=='kaya' and i in PROPRIAS):
        return i,0,None,'legenda'
    else:
        pessoa,j=origem[i]
        take='' if i in PRIMEIRA else '2'
        ini,fim=PRIMEIRA.get(i,(j['start']-.18,j['end']+.22))
        p=SOM/f'{pessoa}{take}.wav'
        x=tratar(p,ini,fim,ALTURA.get(i,1.),RITMO.get(i,1.))
        origem_txt=f'{p.name} [{ini:.3f}–{fim:.3f}]'
    limite=round(HZ*(b-a))
    ativos=np.flatnonzero(abs(x)>.009*max(abs(x).max(),.005))
    if len(ativos)<400:raise ValueError(f'Fala {i} silenciosa em {p}')
    x=x[max(0,ativos[0]-3840):ativos[-1]+5760]
    excedente=len(x)/limite
    if excedente>1.16 and origem_txt=='regravada':raise ValueError(f'Fala {i} excede o tempo em {excedente-1:.0%}. Verifique {p}.')
    if excedente>1.18:print('Ajuste de duração',i,round(excedente,2))
    if excedente>1.002:
        x=np.frombuffer(sp.check_output([FF,'-v','error','-ar','48000','-ac','1','-f','f32le','-i','-',
                 '-af',f'atempo={excedente*1.005:.6f}','-f','f32le','-'], input=x.tobytes()),'<f4').copy()
    x=x[:limite]
    # Medir apenas voz ativa para uma pausa comprida não elevar a frase inteira.
    energia=np.mean(x[:len(x)//960*960].reshape(-1,960)**2,axis=1)
    rms=(energia[energia>max(energia)*.003].mean())**.5
    x*=10**(BASE.get(i,-18.2)/20)/max(rms,.0001)
    x=.91*np.tanh(x/.91)
    x[:480]*=np.linspace(0,1,480)
    x[-960:]*=np.linspace(1,0,960)
    retorno=round(HZ*a)+min(round(.23*HZ),round(.28*(limite-len(x))))
    return i,retorno,x,origem_txt

def gravar(p,x):
    with wave.open(str(p),'wb') as w:
        w.setparams((x.shape[1],2,HZ,0,'NONE',''))
        for y in np.array_split(x,100):w.writeframesraw((np.clip(y,-1,1)*32767).astype('<i2').tobytes())

def mixar(hero,cache):
    grupos=json.loads((SOM/'tomadas.json').read_text(encoding='utf8'))
    origem={o['id']:(g['pessoa'],o) for g in grupos for o in g['ordem']}
    with open(ART/'roteiro/falas.csv',encoding='utf-8-sig',newline='') as f:
        falas=list(csv.DictReader(f))
    assert len(falas)==64
    with wave.open(str(ART/'som/ambientes.wav')) as w:
        assert w.getparams()[:4]==(2,2,HZ,570*HZ)
        fundo=np.frombuffer(w.readframes(w.getnframes()),'<i2').reshape(-1,2).astype(np.float32)/32768.
    vozes=np.zeros_like(fundo)
    ausentes=[]
    with ThreadPoolExecutor(5) as pool, open(cache/'mixagem.csv','w',encoding='utf-8-sig',newline='') as f:
        tabela=csv.writer(f)
        tabela.writerow(['id','origem','inicio','fim'])
        for i,a,x,origem_txt in pool.map(lambda f:editar(f,hero,origem),falas):
            if x is None:
                ausentes.append(i)
                tabela.writerow([i,origem_txt,'',''])
                continue
            b=a+len(x)
            tabela.writerow([i,origem_txt,a/HZ,b/HZ])
            vozes[a:b]+=x[:,None]
            # Reflexões curtas do quarto, da oficina de bronze ou da cozinha.
            cena=int(falas[i-1]['cena'])
            sala=cena in (1,2,3,4,8,10,11)
            ganho=.073 if sala else .027
            for canal in (0,1):
                for eco in range(1,5):
                    d=round(HZ*(.034+.009*canal+.022*eco**1.44))
                    vozes[a+d:b+d,canal]+=x*(ganho/eco)
    gravar(cache/'dialogos.wav',vozes)
    fundo+=vozes
    peak=float(abs(fundo).max())
    if peak>.925:fundo*=.925/peak
    gravar(cache/'mix.wav',fundo)
    print('Mixagem',hero,64-len(ausentes),'falas com voz. Somente em legenda',ausentes)
    print('Pico',round(20*np.log10(abs(fundo).max()),2),'dBFS')
    return ausentes
if __name__=='__main__':
    hero=sys.argv[1] if len(sys.argv)>1 else 'anahi'
    cache=RAIZ/f'Builds/Filme/{hero}'
    cache.mkdir(exist_ok=True,parents=True)
    mixar(hero,cache)

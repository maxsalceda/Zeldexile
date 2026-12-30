"""Mixagem de O salto a 48 kHz. Todos os tempos dos planos usam a base de 60 fps."""
from pathlib import Path
from functools import lru_cache
import os, subprocess as sp
import imageio_ffmpeg, numpy as np

ROOT=Path(__file__).resolve().parents[2]
os.chdir(ROOT)
QA=Path('Builds/Filme/QA')
QA.mkdir(parents=True, exist_ok=True)
D=Path('Art/Filme/Teaser')
S=D.parent/'som'
FF=imageio_ffmpeg.get_ffmpeg_exe()
R=48000
A=3.6
J=1411/60
U=J+498/60
mix=np.zeros((40*R,2),np.float64)
@lru_cache(None)
def read(src):
    b=sp.check_output([FF,'-nostdin','-v','error','-i',str(src),'-vn','-ar',str(R),'-ac','2','-f','f32le','-'])
    return np.frombuffer(b,'<f4').reshape(-1,2)
def put(src,t,lo=0,hi=None,db=0,env=None,attack=.01,release=.04,rate=1,pan=0,echo=False):
    v=read(src)[round(lo*R):None if hi is None else round(hi*R)].astype('f8')
    if rate!=1:
        i=np.arange(0,len(v)-1,rate)
        v=np.stack([np.interp(i,np.arange(len(v)),ch) for ch in v.T],axis=1)
    x=np.arange(len(v))/R
    g=np.clip(np.minimum(x/attack,(len(v)/R-x)/release),0,1)
    if env:
        g*=np.interp(x,*zip(*env))
    v*=g[:,None]*10**(db/20)
    v*=np.sqrt([1-pan,1+pan])
    def place(a,when):
        k=round(when*R)
        n=min(len(a),len(mix)-k)
        if n>0: mix[k:k+n]+=a[:n]
    place(v,t)
    if echo:
        for ms,l,r in [(24,.061,.036),(41,.028,.055),(68,.033,.021),(97,.011,.019),(138,.009,.007)]:
            place(v[:,::-1]*[l,r],t+ms/1000)
def song(tag):
    return next(S.glob('music-*s-'+tag+'.wav'))
def render():
    # A vinheta fornecida fica inteira, com o áudio original.
    put(D/'Salceda_Abertura_4K.mp4',0,0,A,3.2,attack=.001,release=.018)
    # Mesmas vozes da tomada. Alinhar ataques labiais, preservando a velocidade das frases.
    k=D/'Kling-O-Salto.mp4'
    for lo,hi,advance,gain in [(1.025,2.46,0,-2.8),(2.48,5.42,.0417,-2.7),
            (5.44,6.83,0,3.5),(6.9,8.56,.0625,-5.4),(8.84,10.69,.127,-1.45),
            (10.69,14.76,0,-3.8),(14.87,16.8,.060,-1),(16.80,20.58,0,-3.7)]:
        put(k,A+lo-advance,lo,hi,gain,echo=hi<=10.69 or lo==14.87)
    # Substitui o pingo fraco da tomada no instante do primeiro círculo.
    drop=song('e503f9559b35')
    put(drop,A+8/24-.6125+.29,.29,1.78,4.4,echo=True)
    put(drop,A+8/24-.062,.565,1.19,-5.4,rate=.72,pan=-.1)
    sea=song('6cc2ae62641d')
    put(sea,A-.27,0,23.7,14,[(0,0),(.55,.7),(2.4,1),(9,.66),(11,.54),(13,1.26),(15,.71),(16.93,.58),(18,1.3),(20.2,1.02),(21.7,.08),(23.6,0)],attack=.50,release=1)
    score=song('682d325a6060')
    put(score,A,0,25.6,0,[(0,1),(1.3,2.7),(2,1.7),(2.62,1.25),(4.87,1.2),(5.52,2.3),(6.7,2.1),(7.06,1.25),(8.3,1.1),(9.5,1.75),(11,1.82),(11.95,.9),(12.5,.92),(14.2,1.06),(14.82,.42),(16.54,.44),(16.98,.94),(18,.87),(19.5,.85),(21.8,.76),(24,.58)])
    # Vento do planador, o bando, o pouso e os passos são gravações do executável.
    put(D/'ar-pouso.wav',J,0,3.63,0,[(0,3.3),(2.73,3.3),(3.02,.3),(3.24,.34),(3.38,1),(3.63,.84)],attack=.35)
    put(D/'ar-espreita.wav',J+217/60,10/60,50/60,-3,rate=.88)
    put(D/'ar-pouso.wav',J+256/60,4.75,6.56,-9)
    put(D/'voo-tombar.wav',J+349/60,.3,2.81,-8)
    put(D/'vale-olhar.wav',U,.72,3.91,11.5,rate=.91,release=.35)
    put(sea,U-.8,0,4.8,11.6,attack=.77,release=.73)
    drums=song('d1970732f376')
    put(drums,J+.19,0,11.3,-.6,[(0,.61),(1.46,.63),(2.7,.99),(3.52,.88),(4.6,1),(6.47,.87),(7.79,.97),(10,.18)])
    steel=song('ee6e4575e090')
    def swish(t,amp,r=1,pan=0):
        put(steel,t-.26/r,.15,.92,amp,rate=r,pan=pan)
    def metal(t,amp,r=1,pan=0):
        put(steel,t-.215/r,1.89,3.80,amp,rate=r,pan=pan,echo=True)
    def hit(t,amp,r=1,pan=0):
        put(steel,t-.418/r,4.72,6.87,amp,rate=r,pan=pan)
    swish(J-.026,-2,.67)
    put(k,J+3.45-.23,17.03,17.99,-3.65,rate=.96)
    swish(J+4.31,0,.85,-.18)
    metal(J+4.45,-5,1.06,-.18)
    swish(J+4.91,1.9,1.04,.21)
    metal(J+5.016,-3,.84,.22)
    swish(J+5.60,1.4,1.18,-.19)
    swish(J+6.21,2.5,.68,.12)
    hit(J+6.605,-1,.9,-.13)
    swish(J+7.51,2.2,.91,.08)
    metal(J+7.646,-2.9,1.19,-.15)
    # Cordas e violão de Exzel, tema original do filme. Acorde de chegada no logotipo.
    put(S/'fontes/music-136s-262c387fd7d1.wav',36-(126.02-120.6),120.6,130.02,11.5,[(0,.14),(.72,.51),(1.4,.91),(3.93,1.02),(4.6,.88),(5.23,.12),(5.49,.83),(7,1.24),(9.3,.57)],attack=.42,release=.57)
    impact=song('30ef562d0488')
    put(impact,36-.329,0,4.33,1.2,release=.45)
    put(impact,36-.329/.71,0,3,-4.25,rate=.71,release=.5)
    metal(36.045,-7.2,.69)
    put(S/'fontes/music-32s-55716e7595a2.wav',35.88,7.875,12,-3,rate=.88,release=1.1)
    # Limitação suave nos transientes de espada e na entrada do título.
    mix[:]*=1.08
    peak=np.max(np.abs(mix),axis=1)
    knee=.68
    mask=peak>knee
    mix[mask]*=((knee+.185*np.tanh((peak[mask]-knee)/.185))/peak[mask])[:,None]
    mix[-19200:]*=np.linspace(1,0,19200)[:,None]
    # Limitar também os picos entre amostras antes da compressão para AAC.
    sp.run([FF,'-v','error','-y','-f','f32le','-ac','2','-ar','48000','-i','pipe:0',
        '-af','aresample=192000,alimiter=limit=0.82:attack=5:release=60:level=0:latency=1,aresample=48000',
        '-c:a','pcm_s24le',str(D/'Exzel-O-Salto-mix.wav')],input=mix.astype('<f4').tobytes(),check=True)
if __name__=='__main__':
    render()

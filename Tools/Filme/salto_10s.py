"""O salto | corte vertical de 600 quadros. As tomadas do jogo vêm de salto_10s.txt."""
import sys
from pathlib import Path
import subprocess as sp

import numpy as np
from salto_mix import D, FF, R, mix, put, song

B = Path('Builds/Filme/Shorts10')
B.mkdir(parents=True, exist_ok=True)
OUT = D/'Exzel-O-Salto-Shorts-10s.mp4'
ANIME = D/'Kling-O-Salto.mp4'
LOGO = Path('Builds/Teaser/Shorts/cortes/636-lago.mp4')
SALCEDA = D/'Salceda_Abertura_4K.mp4'
VIDEO = B/'corte.mp4'
WAV = B/'mix.wav'
FPS = 60

def ff(*args, data=None):
    sp.run([FF, '-hide_banner', '-nostdin', '-loglevel', 'warning', '-y',
            *map(str,args)], input=data, check=True)

def video():
    # Os tempos de origem são quadros do respectivo vídeo, incluindo o primeiro e excluindo o último.
    # Os tempos de saída são sempre quadros do Short a 60 Hz.
    grade = 'eq=gamma=1.125:contrast=1.045:saturation=1.07'
    phone = 'scale=1920:1080:flags=lanczos,transpose=cclock,'+grade
    blade = 'crop=3264:1836:400:162,'+phone
    def anime(x):
        return f"crop=404:720:'{x}':0,scale=1080:1920:flags=lanczos"
    flight = B/'vertical-salto.mp4'
    fight = B/'vertical-bote.mp4'
    eyes = B/'vertical-encara.mp4'
    cuts = [
        (115, ANIME, 354,400,anime('438')),
        (143, ANIME, 410,441,anime('310+224*exp(-n/5)')),
        (189, ANIME, 452,495,anime('438-37*exp(-n/5)')),
        (259, flight,0,228,phone),
        (282, D/'ar-espreita.mp4',10,47,"crop=608:1080:'656-45*n/23':0,scale=1080:1920:flags=lanczos,"+grade),
        (337, fight,12,83,phone),
        (396, fight,92,164,blade),
        (480, eyes,0,133,phone),
        (580, LOGO,0,40,'null'),
        (600, ANIME,346,354,anime('if(lt(n,12),456,438)')),
    ]
    args = []
    filters = []
    labels = []
    start = 0
    for idx,(stop,src,a,b,transform) in enumerate(cuts):
        count = stop-start
        args.extend(['-threads','3','-i',src])
        # Ao se aproximar do chão, a velocidade diminui progressivamente.
        curve = f'N*1000*{count}/{b-a}'
        if src == flight:
            curve += f'*(0.53+0.47*(N/{b-a})^2)'
        if src == eyes:
            curve += f'*(0.72+0.28*(N/{b-a})^3)'
        v = (f'[{idx}:v]trim=start_frame={a}:end_frame={b},settb=1/60000,setpts={curve},'
             f'fps=60:round=near,tpad=stop_mode=clone:stop=3,trim=end_frame={count},'
             f'{transform},setsar=1,format=yuv420p,settb=1/60,setpts=N')
        if src == LOGO:
            v += '[lago]'
        else:
            v += f'[pl{idx}]'
        filters.append(v)
        labels.append(f'[pl{idx}]')
        start = stop
    assert start == FPS*10
    # Vinheta da produtora integrada ao encerramento, com espaço livre para a interface do celular.
    args.extend(['-threads','3','-i',SALCEDA])
    filters.append(f'[{len(cuts)}:v]trim=start_frame=20:end_frame=120,settb=1/60,setpts=N,'
                   'crop=1860:1368:990:396,scale=320:-2:flags=lanczos,format=rgba,'
                   'colorkey=0x090a0e:0.085:0.12,fade=in:st=0.10:d=0.20:alpha=1[marca]')
    filters.append('[lago][marca]overlay=x=(W-w)/2:y=1244:format=yuv420,setsar=1,settb=1/60,setpts=N[pl8]')
    # Clarões curtos nos cortes de movimento e nos contatos da lâmina.
    film = ''.join(labels)+f'concat=n={len(cuts)}:v=1:a=0,settb=1/60,setpts=N'
    for first, color, track in [(186,'fff3d8',[.07,.15,.32,.47,.27,.15,.07,.03]),
                                (322,'fff4c5',[.10,.19,.08]),
                                (371,'ffe5a2',[.09,.22,.11,.04]),
                                (480,'fff1c1',[.27,.125,.055])]:
        for k, alpha in enumerate(track):
            film += f",drawbox=c=0x{color}@{alpha}:t=fill:enable='eq(n,{first+k})'"
    filters.append(film+'[film]')
    ff('-filter_complex_threads','5',*args,'-filter_complex',';'.join(filters),'-map','[film]',
       '-an','-r',60,'-c:v','libx264','-preset','fast','-crf',16,'-threads',9,'-profile:v','high',
       '-level:v','4.2','-pix_fmt','yuv420p','-color_primaries','bt709','-color_trc','bt709',
       '-colorspace','bt709','-g',120,'-t',10,VIDEO)

def audio():
    mix.fill(0)
    # A fala permanece em tempo real. Os ataques labiais da tomada antecedem o áudio em 60 ms.
    put(ANIME,0,14.81,16.80,-.85,attack=.004,echo=True)
    put(ANIME,1.84,17.06,17.72,-4.7,rate=1.10,release=.13)
    put(ANIME,2.105,17.97,18.54,-6.6,rate=1.10)
    put(ANIME,2.328,18.72,19.77,-4.9)
    put(song('6cc2ae62641d'),1.42,10,14.4,12,[(0,.25),(.85,1),(1.4,1.2),(3,.3),(4,0)],attack=.26)
    put(B/'vertical-salto.wav',2.95,1.78,2.98,6,attack=.23,release=.12)
    put(ANIME,4.10-.22,17.03,17.83,-4.8,rate=.96,release=.15)
    put(D/'ar-espreita.wav',4.19,10/60,51/60,-3.2,rate=.93,attack=.035,release=.08)
    put(B/'vertical-bote.wav',4.73,.25,2.77,-6.7,release=.2)
    put(B/'vertical-encara.wav',6.54,0,1.50,6,release=.17)
    steel=song('ee6e4575e090')
    def blade(kind,at,db,rate=1,pan=0):
        lead,lo,hi = {'ar':(.26,.15,.92),'fio':(.215,1.89,3.8),'chao':(.418,4.72,6.87)}[kind]
        put(steel,at-lead/rate,lo,hi,db,rate=rate,pan=pan,echo=kind=='fio')
    blade('ar',3.12,-1,.72)
    blade('ar',4.85,-.6,1.1,-.16)
    blade('ar',5.24,1,.84,.16)
    blade('chao',323/60,-.4,.93,.08)
    blade('fio',5.77,-5.3,1.05,-.19)
    blade('ar',6.10,1.2,1.15,-.18)
    blade('fio',372/60,-3.2,.86,.18)
    # Os dois acentos fortes das faixas de Exzel coincidem com o primeiro quadro do logo.
    put(song('682d325a6060'),0,13.66,23.66,-.85,[(0,.39),(1.57,.37),(1.91,.80),(2.98,.96),
        (4.2,.77),(6.15,.79),(6.7,1.02),(7.58,1.14),(7.94,.54),(8.2,.80),(9.42,.81),(9.97,.35)],attack=.03,release=.14)
    put(song('d1970732f376'),.27,0,9.73,-3.7,[(0,.29),(1.39,.33),(1.65,.95),(5.99,1),
        (6.52,.67),(7.42,.40),(7.68,1),(9.3,.5)],release=.15)
    impact=song('30ef562d0488')
    put(impact,8-.329,0,2.33,.15,release=.31)
    put(impact,8-.329/.735,0,1.79,-5.3,rate=.735,release=.47)
    blade('fio',8.035,-7.4,.7)
    # O ruído da corrida no final liga a vinheta ao primeiro plano no replay.
    put(ANIME,580/60,14.81-20/60,14.81,-.85,attack=.035,release=.005)
    blade('ar',9.67,-4.7,1.27,-.1)
    out=mix[:10*R].copy()*.845
    out[-4320:]*=np.linspace(1,0,4320)[:,None]
    peak=np.max(np.abs(out),axis=1)
    mask=peak>.68
    out[mask]*=((.68+.17*np.tanh((peak[mask]-.68)/.17))/peak[mask])[:,None]
    ff('-f','f32le','-ar',R,'-ac',2,'-i','pipe:0','-af',
       'aresample=192000,alimiter=limit=0.81:attack=5:release=65:level=0:latency=1,aresample=48000',
       '-c:a','pcm_s24le',WAV,data=out.astype('<f4').tobytes())

def export():
    ff('-i',VIDEO,'-i',WAV,'-map','0:v:0','-map','1:a:0','-c:v','copy','-c:a','aac','-b:a','256k',
       '-ar',R,'-t',10,'-metadata','title=EXZEL | O Salto','-metadata:s:a:0','language=por',
       '-movflags','+faststart',OUT)

if __name__ == '__main__':
    if '--audio' not in sys.argv:
        video()
    if '--video' not in sys.argv:
        audio()
    export()

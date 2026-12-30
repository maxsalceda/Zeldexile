"""Exzel — Em breve. Montagem vertical para Shorts, com um corte de 29 s."""
import sys
from functools import lru_cache
from pathlib import Path
import math
import subprocess as sp
from concurrent.futures import ThreadPoolExecutor
import argparse
from PIL import Image,ImageChops,ImageDraw,ImageFilter
import numpy as np

HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Cerco'))
from montar import BASE,COLOUR,BT709,ROOT,FPS,LIGHT,shot
from cartelas import stamp,title,text_mask,smooth,ease
from letreiros import studio,credit

OUT=ROOT/'Builds/Teaser/Shorts'
WORK=OUT/'cortes'
CHECK=OUT/'provas'
FINAL=OUT/'Exzel-Em-Breve-Shorts.mp4'
END=29*FPS
W,H=1080,1920
# Entrada, tomada, primeiro quadro, luz, deslocamento para baixo em pixels do sensor,
# e lado curto da janela 9:16. A câmera gira na filmagem. O recorte só dá acabamento.
CUT=[
    (0,'presas',12,'fogo',50,1458),
    (13,'olhar',5,'pele',0,1404),
    (22,'impacto',5,'fogo',210,1422),
    (44,'gumes',16,'caverna',320,1584),
    (62,'astros',7,'noite',0,1584),
    (132,'armadilha',7,'campo',80,1530),
    (147,'salto',6,'campo',127,1350),
    (164,'bicada',29,'sol',95,1530),
    (182,'presa',8,'sol',55,1422),
    (199,'enxame',37,'azul',10,1512),
    (216,'daflecha',12,'guerra',110,1350),
    (230,'rufar',6,'grito',80,1512),
    (252,'legiao',18,'tropa',90,1260),
    (280,'botas',7,'guerra',100,1458),
    (301,'muralha',46,'guerra',170,1584),
    (323,'flecheira',42,'guerra',90,1530),
    (344,'frente',26,'guerra',100,1584),
    (361,'choque',11,'guerra',130,1584),
    (377,'fogo',13,'incendio',80,1476),
    (400,'sentinela',44,'caverna',0,1170),
    (424,'toca',4,'caverna',90,1584),
    (450,'revida',6,'caverna',60,1584),
    (481,'colosso',6,'metal',90,1584),
    (524,'ceifador',15,'metal',95,1584),
    (548,'arremate',8,'metal',80,1584),
    (573,'iris',3,'metal',125,1458),
    (599,'vertigem',15,'raios',85,1584),
    (617,'prisma',29,'raios',70,1584),
    (636,'lago',11,'titulo',0,1584)
]
ACCENTS={'gumes':(6,.14),'armadilha':(11,.069),'salto':(10,.048),'bicada':(14,.085),
         'enxame':(8,.065),'legiao':(1,.066),'choque':(12,.095),'fogo':(12,.115),
         'toca':(11,.105),'revida':(16,.095),'colosso':(36,.09),'ceifador':(18,.077),
         'arremate':(16,.103),'prisma':(19,.45)}

def length(i):
    return (CUT[i+1][0] if i+1<len(CUT) else END)-CUT[i][0]

def source(i,skip=0):
    _,name,offset,_,_,_=CUT[i]
    return BASE+['-ss',f'{(offset+skip)/FPS:.8f}','-i',str(OUT/f'cine/t-{name}.mp4')]

def look(i):
    _,name,_,tone,down,short=CUT[i]
    tall=short*16//9
    x=(3840-tall)//2-down
    assert tall*9==short*16 and x>=0 and x+tall<=3840 and short<=1608
    g,c,s,b=LIGHT[tone]
    # Compensar as sombras ao redor dos olhos dos monstros em tela pequena.
    if tone in ('guerra','metal','tropa','grito'): g+=.08; b+=.018
    if tone in ('fogo','pele','caverna'): b+=.012
    if name in ACCENTS:
        n,a=ACCENTS[name]
        b=f"'{b}+{a}*exp(-((n-{n})/1.56)^2)'"
    f=[f'crop={tall}:{short}:{x}:(ih-oh)/2','transpose=cclock',
       f'scale={W}:{H}:flags=lanczos:in_color_matrix=bt709:out_color_matrix=bt709','setsar=1',
       f'eq=gamma={g}:gamma_weight=.83:contrast={c}:saturation={s}:brightness={b}:eval=frame']
    if tone in ('metal','guerra','grito','tropa','incendio'):
        f+=['colorbalance=rs=-0.033:gs=.008:bs=.034:rm=.012:gm=-.008:bh=-.021']
    if tone in ('fogo','pele','caverna'):
        f+=['colorbalance=rs=-.023:gs=.006:bs=.045:bh=-.024']
    if name in ('astros','lago'):
        if name=='astros': f+=['colorbalance=rs=-.046:bs=.063:bm=.036:gm=.013','eq=brightness=-.044:saturation=.92']
        f+=['gblur=sigma=2.1','vignette=PI/4.32']
    else: f+=['vignette=PI/8.7']
    if name=='gumes': f+=['fade=out:s=12:n=7']
    return ','.join(f)

@lru_cache(None)
def letters():
    return text_mask('EM BREVE','pala.ttf',63,.246)

def dust(im,t,burst):
    rng=np.random.default_rng(316)
    glow=Image.new('RGB',(540,960))
    d=ImageDraw.Draw(glow)
    for a,b,c,e in rng.uniform(size=(134,4)):
        if burst:
            age=t-.22*c
            if age<0: continue
            reach=(1-math.exp(-1.98*age))*(98+473*e)
            x=258+math.cos(a*math.tau)*reach
            y=406+math.sin(a*math.tau)*reach*.86-26*age
            opacity=smooth(age*12)*(1-smooth((age-.2-b*1.65)/1.22))
        else:
            x=(a*540+math.sin(t*2+e*8)*8+8*t)%540
            y=(b*960-t*(12+30*e))%960
            opacity=(.43+.57*math.cos(t*2.3+19*c))**2
            if 210<y<606 and 55<x<475: opacity*=.21
        r=.35+1.41*e**4
        color=(255,184,95) if c>.24 else (133,235,250)
        d.ellipse((x-r,y-r,x+r,y+r),fill=tuple(int(v*opacity*(.3+.65*b)) for v in color))
    if burst and t<.41:
        hit=round(248*math.exp(-((t-.064)/.096)**2))
        d.ellipse((45,401,471,409),fill=(hit,hit,int(hit*.65)))
        en=glow.filter(ImageFilter.GaussianBlur(22))
        glow=ImageChops.add(glow,en)
    glow=ImageChops.add(glow,glow.filter(ImageFilter.GaussianBlur(3)))
    im.paste(ImageChops.add(im,glow.resize(im.size,Image.Resampling.BILINEAR)))

def credits(im,t,end):
    # Duas assinaturas no mesmo plano, acima dos controles de reprodução.
    globe,name,small=studio()
    info,logo,word=credit()
    cx=515
    opacity=smooth(t/.32)*(1-smooth((t-end+.31)/.31))
    k=(.934+.064*ease(t/.65)+.006*t)
    y=638+27*(1-ease(t/.66))
    size=784/name.width*k
    dust(im,t,False)
    stamp(im,(255,211,139),globe,cx,y-123*k,size,opacity)
    stamp(im,(255,237,197),name,cx,y,size,opacity)
    stamp(im,(255,241,220),small,cx,y+93*k,size,opacity*smooth((t-.105)/.31))
    rule=Image.new('L',(548,14))
    d=ImageDraw.Draw(rule)
    d.polygon(((0,7),(222,6),(258,7),(222,8)),fill=237)
    d.polygon(((548,7),(326,6),(290,7),(326,8)),fill=237)
    d.polygon(((274,0),(281,7),(274,14),(267,7)),fill=255)
    stamp(im,(255,211,134),rule,cx,876,k,opacity*smooth((t-.22)/.29))
    a=opacity*smooth((t-.28)/.34)
    y=1130+18*(1-ease((t-.28)/.56))
    stamp(im,(250,240,222),info,cx,y-115,539/info.width*k,a)
    l=528/word.width*k
    side=144*k
    gap=31*k
    stamp(im,logo.convert('RGB'),logo.getchannel('A'),cx-(gap+l*word.width)/2,y+18,side/logo.width,a)
    stamp(im,(255,246,232),word,cx+(gap+side)/2,y+18,l,a)

def finale(im,t):
    art,mask,shadow,when,diag=title()
    cx=517
    y=811
    q=868/art.width*(1+.118*(1-ease(t/.66))+.011*t)
    a=np.array(mask,dtype='f')
    if t<.74: a*=np.clip((t*1.75+.17-when)*6.2,0,1)
    stamp(im,(14,3,10),shadow,cx,y,q,.95*smooth((.17+t)/.48))
    stamp(im,art,Image.fromarray(a.astype('u1')),cx,y,q,1)
    glint=.86*np.exp(-((diag+.74-(t-.48)*1.11)/.046)**2)+.66*math.exp(-(t/.16)**2)
    stamp(im,(255,249,217),Image.fromarray(np.clip(glint*a,0,255).astype('u1')),cx,y,q,1)
    dust(im,t,True)
    line=letters()
    s=smooth((t-.23)/.36)
    scale=.25*(.985+.025*t)
    h=1130+(1-s)*20
    stamp(im,(32,5,0),line,cx,h+3,scale,s)
    stamp(im,(255,233,181),line,cx,h,scale,s)
    d=ImageDraw.Draw(im)
    for side in [-1,1]:
        x=cx+side*(line.width*scale*.5+28)
        x2=x+side*(10+88*ease((t-.24)/.41))
        col=tuple(round(s*u+(1-s)*v) for u,v in zip((252,194,104),im.getpixel((int(x),int(h)))))
        d.polygon([(x,h-6),(x+6,h),(x,h+6),(x-6,h)],fill=col)
        d.polygon([(x+side*11,h-1),(x+side*11,h+1),(x2,h)],fill=col)


def display(i,j=0):
    cmd=source(i,j)+['-vf',look(i)+',scale=in_color_matrix=bt709:in_range=tv,format=rgb24',
                     '-frames:v','1','-f','rawvideo','pipe:1']
    im=Image.frombytes('RGB',(W,H),sp.check_output(cmd))
    if CUT[i][1]=='astros': credits(im,j/FPS,length(i)/FPS)
    if CUT[i][1]=='lago': finale(im,j/FPS)
    return im

def preview():
    for name,at in [('astros',38),('lago',32),('colosso',15)]:
        i=next(i for i,c in enumerate(CUT) if c[1]==name)
        im=display(i,at)
        if name=='colosso':
            # Capa opcional, composta com a mesma arte do filme.
            art,mask,shadow,*_=title()
            q=.46
            stamp(im,(15,5,19),shadow,532,307,q,.88)
            stamp(im,art,mask,532,307,q,1)
            sub=letters()
            stamp(im,(20,5,12),sub,535,1573,.27,.97)
            stamp(im,(255,234,179),sub,535,1570,.27,1)
            im.save(OUT/'Exzel-Em-Breve-Capa.jpg',quality=97,subsampling=0)
        im.resize((360,640),Image.Resampling.LANCZOS).save(CHECK/(name+'.jpg'),quality=96)

def segment(i):
    entry,name,*_=CUT[i]
    count=length(i)
    dest=WORK/f'{entry:03d}-{name}.mp4'
    temp=dest.with_suffix('.temp.mp4')
    codec=['-an','-c:v','libx264','-crf','15','-preset','medium','-profile:v','high','-level:v','4.1',
           '-threads','4','-video_track_timescale','24000',*COLOUR,str(temp)]
    if name in ('astros','lago'):
        cmd=source(i)+['-frames:v',str(count),'-vf',look(i)+',scale=in_color_matrix=bt709:in_range=tv,format=rgb24','-f','rawvideo','pipe:1']
        fx='scale=out_color_matrix=bt709:out_range=tv,format=yuv420p'
        fx+=',fade=in:s=0:n=6' if name=='astros' else ',fade=out:s=53:n=7'
        destcmd=BASE+['-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(FPS),'-i','pipe:0','-vf',fx,*codec]
        with sp.Popen(cmd,stdout=sp.PIPE) as dec,sp.Popen(destcmd,stdin=sp.PIPE) as enc:
            for j in range(count):
                im=Image.frombytes('RGB',(W,H),dec.stdout.read(W*H*3))
                if name=='astros': credits(im,j/FPS,count/FPS)
                else: finale(im,j/FPS)
                enc.stdin.write(im.tobytes())
            enc.stdin.close()
            if enc.wait() or dec.wait(): raise RuntimeError(name)
    else:
        shot(source(i),name,count,look(i),codec,W,H)
    report=sp.check_output(BASE+['-i',str(temp),'-progress','pipe:1','-f','null','-']).decode()
    n=int([x.split('=')[1] for x in report.splitlines() if x.startswith('frame=')][-1])
    if n!=count:raise ValueError(f'{name} {n} de {count} quadros')
    temp.replace(dest)
    print(entry,name,count,flush=True)

def assemble():
    shots=[f"file '{f:03d}-{n}.mp4'\n" for f,n,*_ in CUT]
    (WORK/'lista.txt').write_text(''.join(shots),encoding='ascii')
    temp=FINAL.with_suffix('.part.mp4')
    sp.run(BASE+['-f','concat','-i',str(WORK/'lista.txt'),'-i',str(OUT/'mix.wav'),'-map','0:v','-map','1:a',
                 '-c:v','copy',*BT709,'-c:a','aac','-b:a','256k','-ar','48000','-movflags','+faststart',
                 '-metadata','title=Exzel — Em breve','-metadata','artist=Salceda Games',str(temp)],check=True)
    temp.replace(FINAL)
    print(FINAL.name,FINAL.stat().st_size)

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--planos',default='')
    parser.add_argument('--juntar',action='store_true')
    parser.add_argument('--prova',action='store_true')
    opts=parser.parse_args()
    for folder in (CHECK,WORK): folder.mkdir(exist_ok=True,parents=True)
    if opts.prova: preview()
    elif opts.juntar: assemble()
    else:
        jobs=[i for i,c in enumerate(CUT) if not opts.planos or c[1] in opts.planos.split(',')]
        with ThreadPoolExecutor(4) as pool:list(pool.map(segment,jobs))
        if not opts.planos: assemble()



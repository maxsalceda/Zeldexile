"""Exzel | O salto. Versão 9:16 em 2.400 quadros com o som e a sincronia do original.
A captura vertical usa salto_40s.txt (câmera girada 90 graus, -zx4k -zxdireto,
-zxheroi anahi -zxroupa araraazul -zxsem Head) e o ataque de salto_10s.txt.
Para a versão sem HUD e com o novo encerramento, use --revisao.
"""
from pathlib import Path
import math, os, random, shutil, subprocess as sp, sys
import imageio_ffmpeg

ROOT=Path(__file__).resolve().parents[2]
os.chdir(ROOT)
F=imageio_ffmpeg.get_ffmpeg_exe()
D=Path('Art/Filme/Teaser')
B=Path('Builds/Filme/Shorts40')
B.mkdir(exist_ok=True,parents=True)
REVISAO='--revisao' in sys.argv
OUT=D/('Exzel-O-Salto-Shorts-40s-Sem-HUD.mp4' if REVISAO else 'Exzel-O-Salto-Shorts-40s.mp4')
JOGO='jogo-limpo' if REVISAO else 'jogo'
TITULO='titulo-um-dia' if REVISAO else 'titulo'
ORIGINAL=D/'Exzel-O-Salto.mp4'
FPS=60
def run(*args):
    sp.run([F,'-v','error','-xerror','-hide_banner','-nostdin','-y','-filter_complex_threads','5',
            *map(str,args)],check=True)

def render(stem,sources,filters,count):
    ins=[]
    for path in sources:
        ins+=['-threads','3','-i',str(path)]
    graph=';'.join(filters)
    (B/(stem+'.ffgraph')).write_text(';\n'.join(filters),encoding='utf-8')
    if '--prova' in sys.argv:
        run(*ins,'-filter_complex',graph+';[film]scale=360:640[out]','-map','[out]','-an',
            '-pix_fmt','yuv420p','-c:v','libx264','-crf',16,'-preset','ultrafast','-threads',6,
            '-r',60,'-frames:v',count,B/(stem+'-prova.mp4'))
        return
    run(*ins,'-filter_complex',graph,'-map','[film]','-an','-map_metadata','-1',
        '-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-r',60,
        '-fps_mode','cfr','-pix_fmt','yuv420p','-c:v','libx264','-profile:v','high',
        '-level:v','4.2','-preset','fast','-crf','16','-maxrate','34M','-bufsize','66M',
        '-threads','10','-g','120','-frames:v',count,'-video_track_timescale','60000',B/(stem+'.mp4'))

def fadecurve(start,end):
    return f'((1-cos(PI*clip((n-{start})/{end-start},0,1)))/2)'

def track(keys):
    # O centro de atenção muda de direção rapidamente na segunda passada.
    return str(keys[0][1])+''.join(f'+({d-b})*{fadecurve(a,c)}' for (a,b),(c,d) in zip(keys,keys[1:]))

def anime():
    # Não esticar o emblema da Salceda. Estender apenas o fundo escuro da vinheta.
    cuts=[
      (0,54,'402+12*'+fadecurve(0,53)),                          # gota e reflexo
      (54,128,'338+286*'+fadecurve(0,24)+'-10*'+fadecurve(30,73)), # lua, farol e mão
      (128,151,track([(0,474),(6,566),(15,604),(22,548)])),     # braço estendido
      (151,168,'876-32*'+fadecurve(1,16)),                      # detalhe do nó
      (168,203,'395-18*'+fadecurve(0,34)),                      # a resposta
      (203,254,'427-64*'+fadecurve(2,46)),                      # Bastião
      (254,288,'146-58*'+fadecurve(0,25)+'+315*'+fadecurve(26,33)), # reação
      (288,351,'408+60*'+fadecurve(0,22)+'-30*'+fadecurve(22,62)),
      (351,400,'438'),
      (400,449,track([(0,234),(3,190),(6,0),(8,196),(12,521),(17,401),
                     (24,311),(32,316),(37,382),(48,465)])),
      (449,478,'389+49*'+fadecurve(1,14)),
    ]
    graph=['[0:v]trim=end_frame=216,crop=2180:1600:830:280,scale=1080:792:flags=lanczos,'
           'pad=1080:1920:0:564,fillborders=top=564:bottom=564:mode=smear,'
           'setsar=1,format=yuv420p,settb=1/60,setpts=N[studio]']
    labels=['[studio]']
    # A cadência 3:2 é contínua, mesmo nas mudanças de enquadramento.
    for i,(a,b,x) in enumerate(cuts):
        graph.append(f"[1:v]trim=start_frame={a}:end_frame={b},setpts=PTS-STARTPTS,"
                     f"crop=404:720:'{x}':0:exact=1,setsar=1,settb=1/24,setpts=N[cut{i}]")
        labels.append(f'[cut{i}]')
    graph.append(''.join(labels[1:])+f'concat=n={len(cuts)}:v=1:a=0,settb=1/24,setpts=N,'
                 'fps=60:round=near,trim=end_frame=1195,scale=1080:1920:flags=lanczos,'
                 'setsar=1,format=yuv420p,settb=1/60,setpts=N[anime]')
    graph.append('[studio][anime]concat=n=2:v=1:a=0,settb=1/60,setpts=N,'
                 "drawbox=c=0xf2faff@0.10:t=fill:enable='eq(n,1409)',"
                 "drawbox=c=0xf2faff@0.31:t=fill:enable='eq(n,1410)'[film]")
    render('anime',[D/'Salceda_Abertura_4K.mp4',D/'Kling-O-Salto.mp4'],graph,1411)

class Lights:
    def __init__(self,name):
        self.dst=B/(name+'.ass')
        self.lines=[r"""[Script Info]
ScriptType: v4.00+
PlayResX: 1080
PlayResY: 1920
ScaledBorderAndShadow: yes
YCbCr Matrix: TV.709
WrapStyle: 2
[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Exzel,Georgia,101,&H00DFF8FF,&H00DFF8FF,&H00321A08,&H60060301,0,0,0,0,100,100,4,0,1,0,0,5,0,0,0,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text"""]
        self.rng=random.Random(971)
    def line(self,t,d,s,layer=1):
        def tc(f):
            return f'0:00:{f:05.2f}'
        self.lines.append(f'Dialogue: {layer},{tc(t)},{tc(t+d)},Exzel,,0,0,0,,{s}')
    def shape(self,t,d,tags,shape,layer=1):
        self.line(t,d,r'{\an7\fsp0\bord0\shad0\p1'+tags+'}'+shape,layer)
    def light(self,t,d,alpha,col='D1F6FF'):
        self.shape(t,d,rf'\pos(0,0)\c&H{col}&\alpha&H{alpha:02X}&\fad(0,{int(d*1000)})',
                   'm 0 0 l 1080 0 1080 1920 0 1920',4)
    def hit(self,t,x,y,count,big=False):
        rng=self.rng
        for i in range(count):
            a=rng.random()*math.tau
            r=rng.uniform(190,910) if big else rng.uniform(72,286)
            x1,y1=int(x+math.cos(a)*r),int(y+math.sin(a)*r)
            size=rng.randint(2,5)
            tip=size*rng.randint(3,8)
            col=rng.choice(['D7FFFF','A9F1FF','47C0FF'])
            dur=rng.uniform(.32,1.03) if big else rng.uniform(.16,.32)
            self.shape(t+rng.uniform(0,.06 if big else .025),dur,
                rf'\move({x},{y},{x1},{y1})\frz{-math.degrees(a):.1f}\blur1.5\c&H{col}&\fad(7,{int(810*dur)})',
                f'm 0 {size} l {tip} 0 {tip+size} {size} {tip} {2*size}',3)
    def save(self):
        self.dst.write_text('\n'.join(self.lines)+'\n',encoding='utf-8-sig')
        return 'ass='+self.dst.as_posix()

def hud_original(g):
    # O jogo grava a interface só em janela horizontal. Reposicionar os instrumentos
    # da tomada de gameplay nos mesmos instantes, sem copiar o fundo ou os prompts.
    hud=['lt(hypot(X-174,Y-160),115.5)',
         'lt(hypot(X-174,Y-160),132)*lt(Y,222)*lt(X,127)',
         'lt(hypot(X-174,Y-160),132)*gte(X,235)*lt(Y,239)',
         'lt(abs(X-174)+0.65*abs(Y-46),14.8)',
         'lt(hypot(X-348,Y-217),31.5)','lt(hypot(X-412,Y-217),31.5)',
         'between(X,318,710)*between(Y,258,278)','lt(abs(X-709)+abs(Y-268),11)',
         'between(X,318,713)*between(Y,281,294)','lt(abs(X-712)+abs(Y-287),7)']
    g.append("nullsrc=s=736x320:r=60,trim=end_frame=1,format=gray,geq=lum='255*gt("+
             '+'.join(hud)+",0)',gblur=sigma=1.15[mask]")
    g.append('[4:v]trim=end_frame=350,crop=736:320:0:734,format=yuva420p,settb=1/60,setpts=N[hud]')
    g.append('[hud][mask]alphamerge,scale=676:294:flags=lanczos,setsar=1,split=2[map0][map1]')
    g.append('[map0]trim=start_frame=132:end_frame=215,settb=1/60,setpts=N,'
             'fade=in:s=0:n=6:alpha=1,fade=out:s=77:n=6:alpha=1,setpts=N+132[descida]')
    g.append('[map1]trim=start_frame=285:end_frame=350,settb=1/60,setpts=N,'
             'fade=in:s=0:n=4:alpha=1,fade=out:s=60:n=5:alpha=1,setpts=N+256[golpe]')
    g.append('[acao][descida]overlay=28:164:eof_action=pass:repeatlast=0[voo]')
    g.append('[voo][golpe]overlay=28:164:eof_action=pass:repeatlast=0[comhud]')

def game():
    sources=[B/'vertical-pouso.mp4',B/'vertical-espreita.mp4',
             B.parent/'Shorts10/vertical-bote.mp4',B/'vertical-olhar.mp4']
    g=[]
    views=[]
    def shot(idx,a,b,zoom='',gamma=1.138):
        label=f't{len(views)}'
        g.append(f'[{idx}:v]trim=start_frame={a}:end_frame={b},settb=1/60,setpts=N,{zoom}'
                 'scale=1920:1080:flags=lanczos,transpose=cclock,setsar=1,format=yuv420p,'
                 f'eq=gamma={gamma}:contrast=1.048:saturation=1.062[{label}]')
        views.append(f'[{label}]')
    shot(0,0,217)
    shot(1,10,49,'crop=3264:1836:310:162,')
    shot(0,285,350)
    shot(0,357,385,'crop=3168:1782:358:170,')
    shot(2,18,75)
    shot(2,75,167,'crop=3264:1836:400:162,')
    shot(3,48,299,gamma=1.16)
    g.append(''.join(views)+f'concat=n={len(views)}:v=1:a=0,settb=1/60,setpts=N[acao]')
    base='[acao]'
    if not REVISAO:
        sources.append(D/'ar-pouso.mp4')
        hud_original(g)
        base='[comhud]'
    e=Lights('golpes')
    e.light(0,.134,163,'FFF9F1')
    for frame,x,y,alpha in [(298,530,874,201),(345,632,841,209),(396,551,1017,182),(465,733,960,188)]:
        t=frame/FPS
        e.light(t-.005,.086,alpha)
        e.hit(t-.005,x,y,18)
    g.append(base+'settb=1/60,setpts=N,'+e.save()+'[film]')
    render(JOGO,sources,g,749)

def title():
    # Panorâmica sobre a ilustração oficial sem logotipo, voltada para a torre.
    # A marca usa seu próprio canal alfa e entra com o acento do metal.
    sources=[Path('Art/Exzel/Vale.png'),Path('Logotipo EXZEL Dourado com Anel Mágico.png')]
    graph=[
        '[0:v]scale=3412:1920:flags=lanczos:out_color_matrix=bt709,setsar=1,format=yuv444p,'
        "loop=loop=239:size=1:start=0,settb=1/60,setpts=N,crop=1080:1920:'2164+133*n/239':0,"
        'eq=gamma=0.85:contrast=1.02:saturation=1.03,vignette=PI/5.0,format=yuv420p[torre]',
        '[1:v]format=rgba,loop=loop=239:size=1:start=0,settb=1/60,setpts=N,'
        "scale=w='2*round(453+55*exp(-n/5)+9*n/240)':h=-2:eval=frame:flags=lanczos,"
        'setsar=1,format=yuva420p[selo]'
    ]
    fx=Lights('cartela-um-dia' if REVISAO else 'cartela')
    fx.light(0,.238,89)
    fx.hit(0,515,819,79,True)
    fx.shape(0,4,r'\pos(-270,1028)\blur104\c&H210A02&\alpha&H58&\fad(310,0)',
             'm 0 0 l 1620 0 1620 1150 0 1150',0)
    for _ in range(65):
        rng=fx.rng
        x=rng.randint(20,1050)
        y=rng.choice([rng.randint(80,658),rng.randint(1410,2000)])
        s=rng.choice([2,2,2,3,4])
        fx.shape(rng.random()*1.91,rng.uniform(1.55,3.24),
                 rf'\move({x},{y},{x+rng.randint(-66,80)},{y-rng.randint(116,381)})\blur1.5\c&H9DDFFF&\fad(320,650)',
                 f'm 0 {s} l {s} 0 {2*s} {s} {s} {2*s}',1)
    for a,x,y in [(.44,226,730),(.76,507,601),(1.03,740,745),(1.5,851,897),(2.5,356,860)]:
        fx.shape(a,.46,rf'\pos({x-56},{y-28})\c&HDFFFFF&\blur2.2\fad(112,340)',
                 'm 0 28 l 52 26 56 0 60 26 112 28 60 30 56 56 52 30',3)
    if REVISAO:
        fx.line(.40,3.60,r'{\move(518,1171,518,1148,0,470)\fs86\fsp1.4\c&HDCF4FF&\3c&H281307&\4c&H140602&\bord2.4\shad2.8\blur0.7\fad(350,0)}quem sabe eu lanço',5)
        fx.line(1.08,2.92,r'{\move(518,1277,518,1258,0,390)\fs101\fsp2.6\c&HDCF4FF&\3c&H281307&\4c&H140602&\bord2.4\shad2.8\blur0.7\fad(310,0)}um dia...',5)
        cy,delay=1258,.52
    else:
        fx.line(.455,3.55,r'{\move(518,1242,518,1210,0,580)\fsp5\c&HDCF4FF&\3c&H281307&\4c&H140602&\bord2.4\shad2.8\blur0.7\fad(445,0)}Em breve',5)
        cy,delay=1210,0
    for x,delta in [(269,-115),(767,115)]:
        fx.shape(.78+delay,3.22-delay,rf'\pos({x-8},{cy-7})\c&H97DCFF&\fad(305,0)','m 0 7 l 8 0 16 7 8 14',4)
        fx.shape(.87+delay,3.13-delay,rf'\pos({x+min(delta,0)},{cy-1})\c&H8DD6FE&\blur0.6\fad(402,0)',
                 'm 0 1 l 57 0 115 1 57 3',4)
    graph.append('[torre][selo]overlay=x=518-w/2:y=819-h/2:format=yuv420:shortest=1,'
                 'settb=1/60,setpts=N,'+fx.save()+',fade=t=out:s=219:n=20[film]')
    render(TITULO,sources,graph,240)

def assemble():
    # Os cortes têm os mesmos limites do master horizontal. Copiar inclusive os
    # pacotes AAC originais conserva a dublagem completa sem recomprimir o som.
    plan=B/('montagem-sem-hud.ffconcat' if REVISAO else 'montagem.ffconcat')
    plan.write_text('ffconcat version 1.0\n'+''.join(
        f'file {s}.mp4\nduration {n/60:.9f}\n' for s,n in [('anime',1411),(JOGO,749),(TITULO,240)]),
        encoding='utf-8')
    run('-f','concat','-safe',1,'-i',plan,'-i',ORIGINAL,'-map','0:v:0','-map','1:a:0',
        '-map_metadata','-1','-metadata','title=EXZEL | O salto — Shorts',
        '-metadata','artist=Salceda','-metadata:s:a:0','language=por','-metadata:s:a:0',
        'title=Português brasileiro','-c','copy','-bsf:v',
        'h264_metadata=colour_primaries=1:transfer_characteristics=1:matrix_coefficients=1',
        '-video_track_timescale',60000,'-movflags','+faststart',OUT)
    if not REVISAO:
        shutil.copyfile(D/'Exzel-O-Salto.en.srt',OUT.with_suffix('.en.srt'))

if __name__=='__main__':
    for name,fn in [('anime',anime),('jogo',game),('titulo',title),('montar',assemble)]:
        if name=='montar' and '--prova' in sys.argv:
            continue
        if name in sys.argv or not any(s in sys.argv for s in ('anime','jogo','titulo','montar')):
            fn()

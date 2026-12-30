"""Edição a 60 fps. Execute salto_mix.py antes para reconstruir o áudio."""
from pathlib import Path
import math,os,random,subprocess as sp
import imageio_ffmpeg

root=Path(__file__).resolve().parents[2]
os.chdir(root)
D=Path('Art/Filme/Teaser')
Q=Path('Builds/Filme/QA')
Q.mkdir(exist_ok=True,parents=True)
ff=imageio_ffmpeg.get_ffmpeg_exe()
rng=random.Random(954)
ass=r"""[Script Info]
ScriptType: v4.00+
PlayResX: 1920
PlayResY: 1080
ScaledBorderAndShadow: yes
YCbCr Matrix: TV.709
WrapStyle: 2
[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Cartela,Georgia,86,&H00DFF8FF,&H00DFF8FF,&H00321A08,&H60060301,0,0,0,0,100,100,5,0,1,0,0,5,0,0,0,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""
def tm(t):
    s=round(t*100)
    return f"0:00:{s//100:02}.{s%100:02}"
def line(a,b,s,layer=1):
    global ass
    ass+=f"Dialogue: {layer},{tm(a)},{tm(b)},Cartela,,0,0,0,,{s}\n"
def shape(a,b,tags,p,layer=1):
    line(a,b,r"{\an7\fsp0\bord0\shad0\p1"+tags+"}"+p,layer)
def flash(t,alpha,time=.1,tone='D1F6FF'):
    shape(t,t+time,rf"\pos(0,0)\c&H{tone}&\alpha&H{alpha:02X}&\fad(0,{round(time*1000)})",
          'm 0 0 l 1920 0 1920 1080 0 1080',4)
def sparks(t,x,y,total,large=False):
    for j in range(total):
        angle=rng.random()*math.tau
        d=rng.uniform(170,1140) if large else rng.uniform(45,235)
        dx,dy=d*math.cos(angle),d*math.sin(angle)
        x1,y1=round(x+dx*.03),round(y+dy*.03)
        x2,y2=round(x+dx),round(y+dy)
        k=rng.randint(2,5)
        length=k*rng.randint(2,7)
        bright=rng.choice(['DBFFFF','9FEAFF','4EB7FF'])
        a=t+rng.random()*(.09 if large else .035)
        duration=rng.uniform(.4,1.1) if large else rng.uniform(.13,.29)
        shape(a,a+duration,rf'\move({x1},{y1},{x2},{y2})\frz{-angle*180/math.pi:.1f}\blur1\c&H{bright}&\fad(8,{round(830*duration)})',
              f'm 0 {k} l {length} 0 {length+k} {k} {length} {k*2}',3)
# A mudança de material da asa coincide com uma breve rajada de luz.
J=1411/60
flash(J-.025,166,.145,'FFFAF0')
flash(J+5.01,199,.082)
sparks(J+5.005,968,521,16)
flash(J+6.60,182,.105)
sparks(J+6.60,853,551,18)
flash(J+7.65,182,.09)
sparks(J+7.63,678,564,20)
# Cartela. O desenho original já traz o título de Exzel.
shape(36,40,r'\pos(-150,754)\blur120\c&H231005&\alpha&H51&\fad(320,0)','m 0 0 l 2240 0 2240 510 0 510',0)
flash(35.985,99,.249)
sparks(36,960,338,67,True)
for j in range(68):
    x,y=rng.randint(8,1910),rng.randint(520,1190)
    k=rng.choice([2,2,3,4])
    start=36.04+rng.random()*1.23
    shape(start,start+rng.uniform(1.22,2.63),
        rf'\move({x},{y},{x+rng.randint(-65,98)},{y-rng.randint(110,370)})\blur1.4\c&H80DFFF&\fad(270,610)',
        f'm 0 {k} l {k} 0 {k*2} {k} {k} {k*2}',2)
for x,y in [(627,255),(1003,285),(1258,410),(952,99)]:
    start=36.30+x/1650
    shape(start,start+.45,rf'\pos({x-64},{y-26})\c&HDFFFFF&\blur2.2\fad(118,322)',
    'm 0 26 l 60 24 64 0 68 24 128 26 68 28 64 52 60 28',3)
line(36.46,40,r'{\move(960,846,960,822,0,550)\fsp6\c&HDDF8FF&\3c&H261506&\4c&H100500&\bord2.2\shad2.5\blur0.6\fad(460,0)}Em breve',5)
for x,p in [(497,'m 0 1 l 207 0 207 3 0 2'),(1216,'m 0 0 l 207 1 207 2 0 3')]:
    shape(36.84,40,rf'\pos({x},825)\c&H80D7F8&\blur0.5\fad(450,0)',p,4)
for x in (722,1198):
    shape(36.74,40,rf'\pos({x-9},818)\c&H93DBFF&\fad(310,0)','m 0 8 l 9 0 18 8 9 16',4)
(Q/'luz-salto.ass').write_text(ass,encoding='utf-8-sig')
# Master 1080p60. Combate e estúdio nativos a 60 fps, anime a 24 fps com cadência 3:2.
cmd=[ff,'-v','warning','-hide_banner','-nostdin','-y','-filter_complex_threads','5']
inputs=[]
def add(path):
    n=len(inputs)
    inputs.append(path)
    cmd.extend(['-i',str(path)])
    return n
logo='Zeldexile/Assets/Zeldexile/Resources/Exzel.png'
sal=add(D/'Salceda_Abertura_4K.mp4')
anime=add(D/'Kling-O-Salto.mp4')
parts=[]
filters=[]
def part(n,f):
    name='v'+str(len(parts))
    parts.append(f'[{name}]')
    filters.append(f'[{n}:v]{f},setsar=1,format=yuv420p,settb=1/60,setpts=N[{name}]')
part(sal,'trim=end_frame=216,scale=1920:1080:flags=lanczos')
# Fechar o contraplano no rosto de Bastião enquanto ele fala.
part(anime,'trim=end_frame=203,setpts=PTS-STARTPTS,fps=60,trim=end_frame=508,scale=1920:1080:flags=lanczos')
pan="crop=704:396:304:'6+48*(1-cos(PI*clip((n-13)/30,0,1)))'"
part(anime,'trim=start_frame=203:end_frame=254,setpts=PTS-STARTPTS,'+pan+
     ',fps=60,trim=end_frame=127,scale=1920:1080:flags=lanczos,unsharp=5:5:0.26')
part(anime,'trim=start_frame=254:end_frame=478,setpts=PTS-STARTPTS,fps=60,trim=end_frame=560,scale=1920:1080:flags=lanczos')
def shot(clip,first,last,zoom='',grade='eq=gamma=1.14:contrast=1.06:saturation=1.065'):
    src=D/(clip+'.mp4')
    n=inputs.index(src) if src in inputs else add(src)
    part(n,f'trim=start_frame={first}:end_frame={last},setpts=PTS-STARTPTS,'+zoom+grade)
shot('ar-pouso',0,217)
shot('ar-espreita',10,49)
shot('ar-pouso',285,350)
shot('ar-pouso',357,385,'crop=1504:846:152:130,scale=1920:1080:flags=lanczos,')
shot('voo-tombar',18,75)
shot('voo-tombar',75,167,'crop=1504:846:8:142,scale=1920:1080:flags=lanczos,')
shot('vale-olhar',48,299,grade='eq=gamma=1.15:contrast=1.045:saturation=1.058')
n=add(logo)
part(n,"scale=3200:1800:out_color_matrix=bt709,format=yuv444p,zoompan=z='1+0.09*exp(-on/4)+0.00014*on':x='(iw-iw/zoom)*0.5':y='(ih-ih/zoom)*0.38':d=240:fps=60:s=1920x1080")
snd=add(D/'Exzel-O-Salto-mix.wav')
filters.append(''.join(parts)+f"concat=n={len(parts)}:v=1:a=0,settb=1/60,setpts=N,ass=Builds/Filme/QA/luz-salto.ass,fade=t=out:s=2379:n=20[film]")
(Q/'salto.ffgraph').write_text(';\n'.join(filters))
cmd+=['-filter_complex',';'.join(filters),'-map','[film]','-map',f'{snd}:a','-map_metadata','-1',
    '-metadata','title=EXZEL | O salto','-metadata','artist=Salceda','-metadata:s:a:0','language=por',
    '-metadata:s:a:0','title=Português brasileiro','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709',
    '-r','60','-c:v','libx264','-preset','fast','-crf','15','-pix_fmt','yuv420p','-threads','10',
    '-c:a','aac','-b:a','288k','-ar','48000','-movflags','+faststart',str(D/'Exzel-O-Salto.mp4')]
sp.run(cmd,check=True)
sp.run([ff,'-nostdin','-v','error','-y','-i',str(D/'Exzel-O-Salto.mp4'),
    '-map','0:v:0','-map','0:a:0','-c:v','libx264','-crf','19','-maxrate','19M',
    '-bufsize','36M','-preset','fast','-threads','12','-profile:v','high','-level:v','4.2',
    '-pix_fmt','yuv420p','-c:a','copy','-movflags','+faststart',str(D/'Exzel-O-Salto-Web.mp4')],check=True)

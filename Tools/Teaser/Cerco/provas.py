"""Folhas de tomadas do Cerco com a posição de cada quadro."""
import sys, subprocess as sp
from pathlib import Path
from PIL import Image, ImageDraw
from imageio_ffmpeg import get_ffmpeg_exe
base=Path(__file__).resolve().parents[3]/'Builds/Teaser/Cerco'
folder, tag, names, every, cols, wide, light = sys.argv[1:8]
every,cols,w,light=int(every),int(cols),int(wide),float(light)
h=round(w*804/1920)
ims=[]
for n in names.split(','):
    p=base/folder/('t-'+n+'.mp4') if folder!='.' else base/f'Exzel-Em-Breve-{n}.mp4'
    if not p.exists(): print(n,'ausente'); continue
    crop='crop=iw:ih*804/1080,' if folder=='.' else ''
    vf=f"select='not(mod(n,{every}))',{crop}scale={w}:{h},eq=gamma={light},format=rgb24"
    raw=sp.check_output([get_ffmpeg_exe(),'-v','error','-threads','3','-i',str(p),'-vf',vf,'-fps_mode','vfr','-pix_fmt','rgb24','-f','rawvideo','-'])
    size=w*h*3
    for i in range(len(raw)//size):
        im=Image.frombytes('RGB',(w,h),raw[i*size:(i+1)*size])
        d=ImageDraw.Draw(im); label=n+' '+str(i*every)
        d.text((3,0),label,fill='white',stroke_width=2,stroke_fill='black')
        ims.append(im)
if not ims: sys.exit(1)
out=Image.new('RGB',(w*cols,(h+2)*((len(ims)+cols-1)//cols)))
for j,im in enumerate(ims):
    out.paste(im,((j%cols)*w,(j//cols)*(h+2)))
out.save(base/'provas'/f'{tag}.jpg',quality=92,subsampling=0)

"""Folhas de contato dos negativos verticais e do corte."""
from pathlib import Path
import subprocess as sp
import sys
from concurrent.futures import ThreadPoolExecutor
from imageio_ffmpeg import get_ffmpeg_exe
from PIL import Image,ImageDraw

base=Path(__file__).resolve().parents[3]/'Builds/Teaser/Shorts'
ff=get_ffmpeg_exe()
def contact(names,spacing=10,ncols=6,w=162,tag='teste'):
    h=w*16//9
    def decode(n):
        full=n=='filme'
        src=base/'Exzel-Em-Breve-Shorts.mp4' if full else base/'cine'/f't-{n}.mp4'
        vf=f"select='not(mod(n,{spacing}))',"
        if not full: vf+='crop=2816:1584,transpose=cclock,'
        vf+=f'scale={w}:{h},'+('' if full else 'eq=gamma=1.3,')+'format=rgb24'
        raw=sp.check_output([ff,'-v','error','-threads','3','-filter_threads','1','-i',str(src),'-vf',vf,'-fps_mode','vfr','-pix_fmt','rgb24','-f','rawvideo','-'])
        size=w*h*3
        frames=[]
        for i in range(len(raw)//size):
            im=Image.frombytes('RGB',(w,h),raw[i*size:(i+1)*size])
            d=ImageDraw.Draw(im)
            d.text((2,0),n+' '+str(i*spacing),fill='white',stroke_width=2,stroke_fill='black')
            frames.append(im)
        return frames
    with ThreadPoolExecutor(3) as pool: frames=sum(pool.map(decode,names.split(',')),[])
    out=Image.new('RGB',((w+2)*ncols,(h+2)*((len(frames)+ncols-1)//ncols)))
    for j,f in enumerate(frames): out.paste(f,((j%ncols)*(w+2),(j//ncols)*(h+2)))
    out.save(base/'provas'/f'{tag}.jpg',quality=94,subsampling=0)
if __name__=='__main__': contact(sys.argv[1],*map(int,sys.argv[2:5]),sys.argv[5])

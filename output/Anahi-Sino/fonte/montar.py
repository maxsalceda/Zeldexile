"""Monta a prova visual e verifica todos os quadros. Python 3 e imageio-ffmpeg."""
from pathlib import Path
from subprocess import run
import imageio_ffmpeg as ff
import sys, struct
here=Path(__file__).resolve().parent
src=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else here/'animacao'
out=here.parent/'Anahi-O-Sino.mp4'
for n in range(1,241):
    with (src/f'quadro-{n:04}.png').open('rb') as f:
        head=f.read(24)
    if head[:8]!=b'\x89PNG\r\n\x1a\n' or struct.unpack('>II',head[-8:])!=(1920,960):
        raise RuntimeError(f'Imagem incompleta no quadro {n}')
run([ff.get_ffmpeg_exe(),'-hide_banner','-loglevel','error','-n','-framerate','24','-start_number','1',
     '-i',str(src/'quadro-%04d.png'),'-frames:v','240','-an',
     '-vf','fade=t=in:s=0:n=6,fade=t=out:s=230:n=9,scale=out_color_matrix=bt709,format=yuv420p',
     '-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709',
     '-c:v','libx264','-crf','15','-preset','fast','-movflags','+faststart',
     '-metadata','title=Anahí | O sino','-metadata','comment=Exzel · Prova de animação',str(out)],check=True)
n,t=ff.count_frames_and_secs(str(out))
print(out,n,t,out.stat().st_size)
if n!=240 or abs(t-10)>.01:raise RuntimeError('Duração ou contagem de quadros inválida')


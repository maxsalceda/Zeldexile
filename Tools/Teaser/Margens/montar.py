"""Corte a 24 fps, luz, créditos e arquivos de exibição de Margens de Tekoa."""
from pathlib import Path
import argparse
import subprocess as sp
from concurrent.futures import ProcessPoolExecutor
from PIL import Image
from imageio_ffmpeg import get_ffmpeg_exe
from letreiros import ROOT, FPS, salceda, claude, exzel

FF = get_ffmpeg_exe()
WORK = ROOT/'Builds/Teaser/Margens'
END = 48*FPS
# Quadro de entrada no filme, tomada, primeiro quadro da tomada, curva.
# As entradas de 8, 18 e 22 segundos e a resolução no quadro 1010 seguem a orquestra.
CUTS = [
    (0, 'espelho', 3, 'estudio'),
    (96, 'cidade', 4, 'credito'),
    (192, 'cardume', 20, 'agua'),
    (258, 'queda', 4, 'dia'),
    (288, 'sol', 15, 'sombra'),
    (324, 'pingo', 11, 'dia'),
    (366, 'encanto', 4, 'dia'),
    (402, 'asa', 4, 'dia'),
    (432, 'pressagio', 6, 'rosto'),
    (474, 'chamado', 1, 'bando'),
    (504, 'rugido', 20, 'bando'),
    (528, 'fuga', 40, 'poente'),
    (564, 'pinha', 1, 'bando'),
    (588, 'arco', 15, 'rosto'),
    (612, 'disparo', 5, 'poente'),
    (636, 'passada', 21, 'poente'),
    (654, 'lanca', 14, 'poente'),
    (684, 'rasante', 36, 'dia'),
    (714, 'defesa', 8, 'poente'),
    (750, 'gelo', 2, 'magia'),
    (780, 'defesa', 48, 'poente'),
    (804, 'gelo', 44, 'magia'),
    (828, 'incendio', 4, 'magia'),
    (864, 'voo', 15, 'azul'),
    (913, 'planar', 11, 'poente'),
    (963, 'cais', 23, 'poente'),
    (1010, 'horizonte', 6, 'titulo'),
]

# Gama, contraste, saturação, luminosidade. Aumentar a luz nas sombras sem estourar o céu.
LIGHT = {
    'estudio': (.83, .93, .95, -.055), 'credito': (.80, .93, .84, -.031),
    'titulo': (.93, 1.03, .99, -.036), 'dia': (1.13, 1.045, 1.02, .002),
    'agua': (1.06, 1.13, 1.03, 0), 'sombra': (1.31, 1.072, 1.02, 0),
    'rosto': (1.08, 1.038, 1., 0), 'poente': (1.24, 1.072, 1.05, 0),
    'bando': (1.40, 1.05, 1.03, .008), 'azul': (1.42, 1.06, 1.07, .015),
    'magia': (1.27, 1.079, 1.045, .012)
}
TITLES = {'estudio': salceda, 'credito': claude, 'titulo': exzel}
BT709 = ['-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709',
         '-bsf:v','h264_metadata=colour_primaries=1:transfer_characteristics=1:matrix_coefficients=1:video_full_range_flag=0']
COLOUR = [*BT709,'-pix_fmt','yuv420p']
BASE = [FF,'-nostdin','-v','error','-y','-filter_threads','3','-threads','4']


def info(idx):
    start, name, offset, look = CUTS[idx]
    length = (CUTS[idx+1][0] if idx+1<len(CUTS) else END)-start
    if length<=0: raise ValueError(name)
    return start, length, name, offset, look


def grade(idx, scale):
    start, length, _, _, look = info(idx)
    gamma,contrast,sat,brightness = LIGHT[look]
    filters = [f'scale={1920*scale}:{804*scale}:flags=lanczos:in_color_matrix=bt709:out_color_matrix=bt709']
    # Lâmina, bloqueio, descarga. A luz acompanha o contato e some em poucos quadros.
    accents = {654:(18,.085),714:(24,.076),780:(12,.082),804:(9,.077),828:(14,.12)}
    if start in accents:
        at, strength = accents[start]
        brightness = f"'{brightness}+{strength}*exp(-((n-{at})/1.65)^2)'"
    filters.append(f'eq=gamma={gamma}:gamma_weight=0.83:contrast={contrast}:saturation={sat}:brightness={brightness}:eval=frame')
    if look in TITLES:
        filters += [f'gblur=sigma={scale*(2.7 if look=="credito" else 1.65)}', 'vignette=PI/4.5']
    else:
        filters += ['vignette=PI/8.5']
    return ','.join(filters)


def negative(idx, scale, src, skip=0, count=None):
    _, length, name, offset, _ = info(idx)
    return BASE+['-ss', f'{(offset+skip)/FPS:.7f}', '-i', str(src/f't-{name}.mp4'),
                 '-frames:v', str(length if count is None else count)]


def titles(idx,scale,src,skip=0,count=None):
    start,length,name,_,look = info(idx)
    w,h = 1920*scale, 804*scale
    cmd = negative(idx,scale,src,skip,count)+['-vf',grade(idx,scale)+',scale=in_color_matrix=bt709:in_range=tv,format=rgb24',
                                                '-f','rawvideo','pipe:1']
    with sp.Popen(cmd,stdout=sp.PIPE) as decoder:
        for j in range(count or length):
            raw = decoder.stdout.read(w*h*3)
            if len(raw)!=w*h*3: raise RuntimeError(f'{name} acabou no quadro {j}')
            im = Image.frombytes('RGB',(w,h),raw)
            t = (skip+j)/FPS
            TITLES[look](im,t,length/FPS)
            yield im
        if decoder.wait(): raise RuntimeError(name)


def segment(args):
    idx,scale,src,work = args
    start,length,name,_,look = info(idx)
    file = work/f'{start:04}-{name}.mp4'
    dest = file.with_suffix('.temp.mp4')
    full = scale==2
    encode = ['-an','-c:v','libx264','-profile:v','high','-preset','fast' if full else 'veryfast',
              '-crf','15' if full else '16','-threads','5','-video_track_timescale','24000',*COLOUR,str(dest)]
    pad = f'pad={1920*scale}:{1080*scale}:0:{138*scale}:black'
    if look not in TITLES:
        sp.run(negative(idx,scale,src)+['-vf',grade(idx,scale)+','+pad,*encode],check=True)
    else:
        f = 'scale=out_color_matrix=bt709:out_range=tv,format=yuv420p,'
        if look=='estudio': f += 'fade=in:s=0:n=13,fade=out:s=86:n=10,'
        if look=='credito': f += 'fade=in:s=0:n=9,'
        if look=='titulo': f += f'fade=out:s={length-28}:n=25,'
        cmd = BASE+['-f','rawvideo','-s',f'{1920*scale}x{804*scale}','-pix_fmt','rgb24','-r','24','-i','pipe:0','-vf',f+pad,*encode]
        with sp.Popen(cmd,stdin=sp.PIPE) as encoder:
            for frame in titles(idx,scale,src): encoder.stdin.write(frame.tobytes())
            encoder.stdin.close()
            if encoder.wait(): raise RuntimeError(name)
    # Contar os quadros realmente decodificados evita que uma tomada curta desloque o som.
    audit = sp.check_output(BASE+['-i',str(dest),'-progress','pipe:1','-f','null','-']).decode()
    frames = int([s.split('=')[1] for s in audit.splitlines() if s.startswith('frame=')][-1])
    if frames != length: raise RuntimeError(f'{name}: {frames} quadros para {length} no corte')
    dest.replace(file)
    print(file.name,frames,flush=True)


def assemble(scale,work):
    parts = [f'{start:04}-{name}.mp4' for start,name,_,_ in CUTS]
    (work/'filme.txt').write_text(''.join(f"file '{p}'\n" for p in parts))
    title = 'Exzel - Margens de Tekoa'
    video = WORK/('Exzel-Margens-de-Tekoa-4K.mp4' if scale==2 else 'provas/corte.mp4')
    sp.run(BASE+['-f','concat','-i',str(work/'filme.txt'),'-i',str(WORK/'mix.wav'),'-map','0:v','-map','1:a',
                 '-c:v','copy',*BT709,'-c:a','aac','-b:a','320k','-movflags','+faststart','-metadata','title='+title,
                 '-metadata','artist=Salceda Games',str(video)],check=True)
    if scale==2:
        for height,crf,label in [(1080,16,'1080p'),(720,20,'celular')]:
            sp.run(BASE+['-i',str(video),'-vf',f'scale=-2:{height}:flags=lanczos','-c:v','libx264','-preset','medium',
                         '-crf',str(crf),*COLOUR,'-c:a','copy','-movflags','+faststart',
                         str(WORK/f'Exzel-Margens-de-Tekoa-{label}.mp4')],check=True)


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--ensaio',action='store_true')
    p.add_argument('--prova',action='store_true')
    p.add_argument('--planos',type=str,help='Tomadas a renderizar, separadas por vírgula')
    p.add_argument('--juntar',action='store_true')
    opt=p.parse_args()
    scale = 1 if opt.ensaio else 2
    src = WORK/('ensaio' if opt.ensaio else 'cine')
    work = WORK/('cortes' if opt.ensaio else 'negativo')
    work.mkdir(exist_ok=True)
    if opt.prova:
        for idx,(_,name,_,look) in enumerate(CUTS):
            if look not in TITLES: continue
            if opt.planos and name not in opt.planos.split(','): continue
            for im in titles(idx,scale,src,39,1): im.save(WORK/f'provas/{look}.jpg',quality=95)
    else:
        if not opt.juntar:
            jobs = [(i,scale,src,work) for i,c in enumerate(CUTS) if not opt.planos or c[1] in opt.planos.split(',')]
            with ProcessPoolExecutor(4) as pool: list(pool.map(segment,jobs))
        if not opt.planos: assemble(scale,work)

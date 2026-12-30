"""Corte a 24 fps, luz, créditos e arquivos de exibição de O Cerco."""
from pathlib import Path
import argparse
import subprocess as sp
from concurrent.futures import ProcessPoolExecutor
from PIL import Image
from imageio_ffmpeg import get_ffmpeg_exe
from cartelas import ROOT, FPS, salceda, claude, exzel, aviso_gameplay

FF = get_ffmpeg_exe()
WORK = ROOT/'Builds/Teaser/Cerco'
END = 60*FPS
# Quadro de entrada no filme, tomada, primeiro quadro da tomada, curva.
# O golpe de abertura fica suspenso até a volta à toca. A carga começa em 25 s.
CUTS = [
    (0, 'presas', 5, 'fogo'),
    (9, 'olhar', 6, 'pele'),
    (18, 'impacto', 3, 'fogo'),
    (43, 'gumes', 19, 'caverna'),
    (66, 'vale', 19, 'noite'),
    (126, 'astros', 24, 'estudio'),
    (204, 'trilha', 9, 'credito'),
    (288, 'armadilha', 3, 'campo'),
    (316, 'salto', 44, 'campo'),
    (348, 'bicada', 5, 'sol'),
    (390, 'presa', 2, 'sol'),
    (405, 'gancho', 12, 'sol'),
    (434, 'arvore', 4, 'sol'),
    (456, 'alvorada', 42, 'lua'),
    (480, 'enxame', 8, 'azul'),
    (540, 'daflecha', 4, 'guerra'),
    (564, 'rufar', 7, 'grito'),
    (600, 'legiao', 24, 'tropa'),
    (642, 'flanco', 27, 'tropa'),
    (665, 'botas', 5, 'guerra'),
    (694, 'muralha', 40, 'guerra'),
    (724, 'flecheira', 20, 'guerra'),
    (754, 'frente', 16, 'guerra'),
    (778, 'choque', 10, 'guerra'),
    (802, 'fogo', 7, 'incendio'),
    (834, 'brasas', 1, 'brasas'),
    (857, 'sentinela', 20, 'caverna'),
    (910, 'rugir', 6, 'fogo'),
    (936, 'escudo', 5, 'caverna'),
    (951, 'toca', 2, 'caverna'),
    (988, 'revida', 7, 'caverna'),
    (1033, 'toca', 79, 'caverna'),
    (1057, 'noite', 40, 'guerra'),
    (1080, 'duelo', 23, 'guerra'),
    (1106, 'colosso', 6, 'metal'),
    (1136, 'punho', 7, 'metal'),
    (1160, 'ceifador', 11, 'metal'),
    (1195, 'arremate', 10, 'metal'),
    (1229, 'iris', 2, 'metal'),
    (1260, 'lume', 11, 'raios'),
    (1281, 'vertigem', 20, 'raios'),
    (1306, 'prisma', 36, 'raios'),
    (1320, 'lago', 6, 'titulo'),
]

# Gama, contraste, saturação e exposição, ajustados em cada ambiente.
LIGHT = {
    'fogo': (1.19,1.107,.96,.007), 'pele': (1.30,1.075,1.,.012),
    'caverna': (1.24,1.08,.968,.009), 'brasas': (.94,1.05,.965,-.018),
    'noite': (1.27,1.095,.93,.016), 'lua': (1.16,1.06,.94,.012),
    'estudio': (1.13,.98,.85,-.012), 'credito': (1.08,.96,.75,-.021),
    'titulo': (1.09,1.,.92,-.051), 'campo': (1.11,1.05,.987,0),
    'sol': (1.22,1.075,1.,.006), 'azul': (1.39,1.097,1.16,.012),
    'tropa': (1.65,1.159,1.045,.004), 'guerra': (1.55,1.15,1.021,.013),
    'grito': (1.51,1.17,1.018,.004), 'metal': (1.52,1.116,1,.006),
    'raios': (1.26,1.086,1.015,.009), 'incendio': (1.42,1.13,1.,.009)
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
    # A luz sobe brevemente nos contatos do porrete, do escudo, das runas e da lâmina.
    accents = {43:(3,.165),288:(17,.055),316:(22,.06),348:(34,.083),405:(12,.087),434:(9,.096),
               480:(35,.066),600:(1,.054),778:(13,.108),802:(18,.116),951:(13,.117),
               988:(16,.108),1033:(9,.094),1136:(9,.137),1160:(21,.085),1195:(14,.121),
               1260:(9,.12),1306:(14,.50)}
    if start in accents:
        at, strength = accents[start]
        brightness = f"'{brightness}+{strength}*exp(-((n-{at})/1.65)^2)'"
    filters.append(f'eq=gamma={gamma}:gamma_weight=0.83:contrast={contrast}:saturation={sat}:brightness={brightness}:eval=frame')
    if look in ('noite','estudio','credito','lua','azul'):
        filters.append('colorbalance=rs=-0.028:gs=-0.005:bs=0.049:bm=0.025:gm=0.01')
    if look in ('metal','tropa','guerra','grito','incendio'):
        filters.append('colorbalance=rs=-0.037:gs=0.012:bs=0.035:rm=0.013:gm=-0.007:bh=-0.022')
    if look in ('fogo','pele','caverna'):
        filters.append('colorbalance=rs=-0.027:gs=0.006:bs=0.050:bh=-0.021')
    if start==43: filters.append('fade=out:s=14:n=10')
    if start==66: filters.append('fade=in:s=0:n=11')
    if look in TITLES:
        filters += [f'gblur=sigma={scale*(2.7 if look=="credito" else 1.65)}', 'vignette=PI/4.5']
    else:
        filters += ['vignette=PI/8.5']
    return ','.join(filters)


def negative(idx,src,skip=0):
    _, _, name, offset, _ = info(idx)
    return BASE+['-ss', f'{(offset+skip)/FPS:.7f}', '-i', str(src/f't-{name}.mp4')]


def shot(source,name,count,filters,codec,width,height):
    """O aviso atravessa os quatro cortes iniciais e sai junto com o golpe."""
    frames = ['-frames:v',str(count)]
    if name not in ('presas','olhar','impacto','gumes'):
        sp.run(source+frames+['-vf',filters,*codec],check=True)
        return
    layer,top = aviso_gameplay(width,height)
    overlay = ['-f','rawvideo','-pix_fmt','rgba','-s',f'{width}x{layer.height}',
               '-framerate',str(FPS),'-i','pipe:0']
    opacity = ''
    if name=='gumes':
        opacity = f',fade=out:s={count-9}:n=8:alpha=1'
    graph = (f'[0:v]{filters},format=yuv420p[film];'
             f'[1:v]loop=loop={count-1}:size=1:start=0,setpts=N/({FPS}*TB){opacity},'
             f'scale=out_color_matrix=bt709:out_range=tv,format=yuva420p[info];'
             f'[film][info]overlay=0:{top}:shortest=1')
    sp.run(source+overlay+frames+['-filter_complex_threads','3','-filter_complex',graph,*codec],
           input=layer.tobytes(),check=True)


def titles(idx,scale,src,skip=0,count=None):
    start,length,name,_,look = info(idx)
    w,h = 1920*scale, 804*scale
    cmd = negative(idx,src,skip)+['-frames:v',str(count or length),'-vf',grade(idx,scale)+',scale=in_color_matrix=bt709:in_range=tv,format=rgb24',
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
        shot(negative(idx,src),name,length,grade(idx,scale)+','+pad,encode,1920*scale,1080*scale)
    else:
        f = 'scale=out_color_matrix=bt709:out_range=tv,format=yuv420p,'
        if look=='titulo': f += f'fade=out:s={length-25}:n=23,'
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
    title = 'Exzel - Em breve'
    video = WORK/('Exzel-Em-Breve-4K.mp4' if scale==2 else 'provas/corte.mp4')
    sp.run(BASE+['-f','concat','-i',str(work/'filme.txt'),'-i',str(WORK/'mix.wav'),'-map','0:v','-map','1:a',
                 '-c:v','copy',*BT709,'-c:a','aac','-b:a','320k','-movflags','+faststart','-metadata','title='+title,
                 '-metadata','artist=Salceda Games',str(video)],check=True)
    if scale==2:
        for height,crf,label in [(1080,16,'1080p'),(720,20,'celular')]:
            sp.run(BASE+['-i',str(video),'-vf',f'scale=-2:{height}:flags=lanczos','-c:v','libx264','-preset','medium',
                         '-crf',str(crf),*COLOUR,'-c:a','copy','-movflags','+faststart',
                         str(WORK/f'Exzel-Em-Breve-{label}.mp4')],check=True)


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--ensaio',action='store_true')
    p.add_argument('--prova',action='store_true')
    p.add_argument('--planos',type=str,help='Tomadas a renderizar, separadas por vírgula')
    p.add_argument('--juntar',action='store_true')
    opt=p.parse_args()
    scale = 1 if opt.ensaio else 2
    src = WORK/'cine'
    work = WORK/('cortes' if opt.ensaio else 'negativo')
    work.mkdir(exist_ok=True)
    (WORK/'provas').mkdir(exist_ok=True)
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



"""Produz o MP4 e separa imagem, diálogos e mix. Execute na raiz do projeto."""
import argparse, os, re, sys, subprocess as sp, shutil
from pathlib import Path
import legendar, mixar, mapa

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Art/Filme'
FF=mixar.FF

def capitulos(heroi,arq):
    caderno=(ART/'roteiro/Roteiro-de-gravacao.md').read_text(encoding='utf8')
    entradas=re.findall(r'^### (\d\d) · (.*?) · (\d\d):(\d\d)–(\d\d):(\d\d)',caderno,re.M)
    assert len(entradas)==14
    texto=';FFMETADATA1\ntitle=EXZEL · Quando eu acordar · '+legendar.NAMES[heroi]+'\n'
    end=0
    for n,titulo,ma,sa,mb,sb in entradas:
        a,b=60*int(ma)+int(sa),60*int(mb)+int(sb)
        assert a==end and a<b
        texto+=f'[CHAPTER]\nTIMEBASE=1/1000\nSTART={a*1000}\nEND={b*1000}\ntitle={n} · {titulo}\n'
        end=b
    assert end==570
    arq.write_text(texto,encoding='utf8')

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--heroi',choices=['anahi','kaya'],default='anahi')
    p.add_argument('--reusar-video',action='store_true',help='Mantém o corte limpo já montado em Builds/Filme.')
    p.add_argument('--permitir-previa',action='store_true',help='Autoriza montar Kaya mantendo sem áudio as falas próprias ainda não gravadas.')
    args=p.parse_args()
    h=args.heroi
    os.chdir(ROOT)
    cache=Path('Builds/Filme')/h
    cache.mkdir(parents=True,exist_ok=True)
    ausentes=mixar.mixar(h,cache)
    if h=='kaya' and mixar.PROPRIAS.intersection(ausentes) and not args.permitir_previa:
        sys.exit('Faltam falas próprias de Kaya. Grave-as no Estudio.html ou use --permitir-previa para a cópia de trabalho legendada.')
    legendar.main(h)
    mapa.mapa()
    capitulos(h,cache/'capitulos.txt')
    mudo=cache/'limpo.mp4'
    if not args.reusar_video or not mudo.is_file():
        sp.run([sys.executable,str(ROOT/'Tools/Filme/filmar.py'),h],check=True)
    nome='Exzel-Quando-eu-acordar-'+h.title()
    if h=='kaya' and ausentes:nome+='-previa'
    destino=ART/(nome+'.mp4')
    saida=cache/'aprovacao.mp4'
    cmd=[FF,'-hide_banner','-v','error','-stats_period','10','-stats','-y','-i',mudo,'-i',cache/'mix.wav','-f','ffmetadata','-i',cache/'capitulos.txt',
        '-map','0:v','-map','1:a','-map_metadata','2','-map_chapters','2',
        '-vf',f'ass={cache.as_posix()}/legendas.ass','-metadata:s:a:0','language=por',
        '-c:v','h264_nvenc','-preset','p6','-tune','hq','-rc','vbr','-cq','17','-b:v','0','-maxrate','15M','-bufsize','25M',
        '-profile:v','high','-g','48','-pix_fmt','yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709',
        '-c:a','aac','-ar','48000','-b:a','256k','-movflags','+faststart','-t','570',saida]
    sp.run(cmd,check=True)
    # Decodificar do início ao fim antes de trocar a cópia pronta.
    teste=sp.run([FF,'-v','error','-xerror','-progress','pipe:1','-nostats','-i',saida,'-map','0:v','-map','0:a','-f','null','-'],
                  check=True,capture_output=True,text=True)
    (cache/'decodificacao.txt').write_text(teste.stdout,encoding='utf8')
    frames=int(re.findall('frame=(\\d+)',teste.stdout)[-1])
    assert frames==13680,frames
    saida.replace(destino)
    if h=='anahi':
        wav=ART/'som/Mix-Anahi.wav'
        mp3=ART/'som/Mix-Anahi.mp3'
        shutil.copyfile(cache/'mix.wav',wav)
        sp.run([FF,'-y','-v','error','-i',wav,'-c:a','libmp3lame','-q:a','2',mp3],check=True)
        sp.run([FF,'-v','error','-xerror','-i',mp3,'-f','null','-'],check=True)
    print(destino,frames,'quadros',destino.stat().st_size,'bytes',flush=True)
if __name__=='__main__':main()

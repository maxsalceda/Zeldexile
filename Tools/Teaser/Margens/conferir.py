"""Decodifica cada exportação, verifica o relógio, as pausas e a faixa de som."""
import re
import subprocess
from montar import FF, WORK, FPS, END


def check(label,width,height):
    path = WORK/f'Exzel-Margens-de-Tekoa-{label}.mp4'
    command = [FF,'-hide_banner','-nostats','-xerror','-i',str(path),
               '-vf','scale=400:224,blackdetect=d=0.17:pic_th=0.98:pix_th=0.04,freezedetect=n=0.0008:d=0.45,showinfo=checksum=0',
               '-af','silencedetect=n=-55dB:d=0.5,ebur128=peak=true','-fps_mode','passthrough','-f','null','-']
    result = subprocess.run(command,stdin=subprocess.DEVNULL,stderr=subprocess.PIPE,encoding='utf8',errors='replace')
    if result.returncode: raise RuntimeError(result.stderr[-1300:])
    report = result.stderr
    source,_,_ = report.partition('Stream mapping:')
    if not all(v in source for v in (f'{width}x{height}',f'{FPS} fps','Video: h264','bt709,','Audio: aac','48000 Hz, stereo')):
        raise ValueError(source)
    times = [float(t) for t in re.findall(r'n:\s*\d+\s+pts:\s*\d+\s+pts_time:([\d.]+)',report)]
    if len(times)!=END or max(abs(t-i/FPS) for i,t in enumerate(times))>.001:
        raise ValueError(f'{path.name}: falha na cadência ({len(times)} quadros)')
    gaps = [line for line in report.splitlines() if any(key in line for key in ('black_start:','freeze_start:', 'silence_start:'))]
    if gaps: raise ValueError(f'{path.name}: {gaps}')
    peak = float(re.findall(r'Peak:\s*([-\d.]+) dBFS',report)[-1])
    loudness = float(re.findall(r'I:\s*([-\d.]+) LUFS',report)[-1])
    if peak>-1 or abs(loudness+14)>1: raise ValueError(f'{path.name}: revisar volume')
    print(f'{path.name} | {len(times)} quadros | {len(times)/FPS:.2f} s | {loudness} LUFS | {peak} dBTP')


if __name__=='__main__':
    for variant in [('4K',3840,2160),('1080p',1920,1080),('celular',1280,720)]:
        check(*variant)

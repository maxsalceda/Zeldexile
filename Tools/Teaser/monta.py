"""Monta o teaser: cartelas, tomadas, cor, textos, som.

python monta.py <pasta das tomadas> <trilha.wav> <saida.mp4> [1|2] [de ate]     o corte está em corte.py
python monta.py <pasta das tomadas> <trilha.wav> <vídeo pronto.mp4> som     troca só o som de um vídeo inteiro já montado
1 = 1920x1080, 2 = 3840x2160. "de ate" (segundos) monta só os trechos que tocam esse intervalo, para conferir.
"""
import sys, subprocess, wave, os, tempfile
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
import imageio_ffmpeg
from corte import *
FF = imageio_ffmpeg.get_ffmpeg_exe()
ROOT = Path(__file__).resolve().parents[2]
R = 48000
PALA = 'C:/Windows/Fonts/pala.ttf'

def smooth(v):
    z = np.clip(v, 0, 1); return z*z*(3-2*z)
def out(v): return 1-(1-np.clip(v, 0, 1))**3

def spaced(text, size, track, K, fill=255):
    """A line of letters as a mask, with air between them (in ems)."""
    f = ImageFont.truetype(PALA, int(size*K)); gap = track*size*K
    w = sum(f.getlength(c)+gap for c in text)-gap; pad = int(size*K)
    im = Image.new('L', (int(w)+2*pad, int(size*K*1.5)+pad)); d = ImageDraw.Draw(im); x = pad
    for c in text:
        d.text((x, pad//2), c, font=f, fill=fill); x += f.getlength(c)+gap
    return im

def place(base, colour, mask, cx, cy, scale=1., gain=1.):
    """Paints a mask centred on a point, at any size, without jumping from pixel to pixel."""
    W, H = base.size; w, h = mask.size
    x0, y0, x1, y1 = int(cx-w*scale/2)-2, int(cy-h*scale/2)-2, int(cx+w*scale/2)+3, int(cy+h*scale/2)+3
    x0, y0, x1, y1 = max(0, x0), max(0, y0), min(W, x1), min(H, y1)
    s = 1/scale
    m = mask.transform((x1-x0, y1-y0), Image.AFFINE, (s, 0, w/2+(x0-cx)*s, 0, s, h/2+(y0-cy)*s), Image.BICUBIC)
    if gain < 1: m = m.point(lambda p: int(p*gain))
    if isinstance(colour, tuple): base.paste(colour, (x0, y0, x1, y1), m)
    else: base.paste(colour.transform((x1-x0, y1-y0), Image.AFFINE, (s, 0, w/2+(x0-cx)*s, 0, s, h/2+(y0-cy)*s), Image.BICUBIC), (x0, y0), m)

def glow(W, H, colour, cx, cy, rx, ry, dither):
    y, x = np.mgrid[0:H, 0:W].astype('f')
    g = np.exp(-(((x-cx*W)/(rx*W))**2+((y-cy*H)/(ry*H))**2))
    return g[..., None]*np.array(colour, 'f')+dither

def frames_claude(K, n):
    W, H = 1920*K, 1080*K; rng = np.random.default_rng(1)
    noise = rng.uniform(-.5, .5, (H, W, 1)).astype('f')
    bg = np.array((20, 18, 17), 'f')+glow(W, H, (22, 13, 9), .5, .5, .34, .42, noise)
    base = Image.fromarray(np.clip(bg, 0, 255).astype('u1'))
    L = 420
    logo = Image.open(ROOT/'Art/Teaser/claude-logo.png').convert('RGBA').resize((L*K, L*K), Image.LANCZOS)
    a = np.array(logo.getchannel('A')).astype('f')
    y, x = np.mgrid[0:L*K, 0:L*K].astype('f')/(L*K)-.5; r = np.hypot(x, y)*2
    top, name = spaced('Criado com', 50, .08, K), spaced('Claude', 82, .02, K)
    for i in range(n):
        t = i/FPS*1.4; im = base.copy(); fade = 1-smooth((t-3.55)/.6); drift = 1+.012*t
        # The whole mark appears, its rays open together, and it turns a little into place.
        u = float(out((t-.4)/1.2)); grow = .5+.75*u
        m = Image.fromarray(np.clip(a*np.clip((grow-r)*14, 0, 1), 0, 255).astype('u1'))
        if u < 1: m = m.rotate(50*(1-u), Image.BICUBIC)
        k = .62*drift*(.55+.45*u)
        place(im, (232, 224, 214), top, W/2, H*.5-205*K*drift, drift, float(smooth((t-.25)/.8)*fade))
        place(im, (217, 119, 87), m, W/2, H*.5, k, float(smooth((t-.4)/.35)*fade))
        place(im, (240, 234, 226), name, W/2, H*.5+212*K*drift, drift, float(smooth((t-1.15)/.8)*fade))
        yield im if fade > 0 or True else im

def frames_salceda(K, n):
    W, H = 1920*K, 1080*K; rng = np.random.default_rng(2)
    noise = rng.uniform(-.5, .5, (H, W, 1)).astype('f')
    bg = np.array((3, 6, 13), 'f')+glow(W, H, (10, 22, 38), .5, .52, .42, .40, noise)
    dark, warm = np.array((20, 18, 17), 'f'), bg
    word = spaced('SALCEDA GAMES', 92, .24, K); w, h = word.size
    grad = np.zeros((h, w, 3), 'f'); v = np.linspace(0, 1, h)[:, None]
    lo, hi = np.array((150, 104, 44), 'f'), np.array((255, 232, 176), 'f')
    grad[:] = (hi+(lo-hi)*smooth((v-.3)/.45)).reshape(h, 1, 3)
    X = (np.arange(w)/w)[None, :, None]; Yg = (np.arange(h)/h)[:, None, None]
    for i in range(n):
        t = i/FPS*1.2; enter = smooth(t/.7); im = Image.fromarray(np.clip(dark+(warm-dark)*enter, 0, 255).astype('u1'))
        fade = 1-smooth((t-2.95)/.6); drift = 1+.011*t
        shine = np.exp(-((X+Yg*.06-(t-1.15)*.95)/.045)**2)
        gold = Image.fromarray(np.clip(grad+shine*np.array((120, 130, 140), 'f'), 0, 255).astype('u1'))
        reveal = np.clip((smooth((t-.3)/1.1)*1.35-np.abs(X[0, :, 0]-.5)*2*.9)*3, 0, 1)
        m = Image.fromarray((np.array(word).astype('f')*reveal[None, :]).astype('u1'))
        place(im, gold, m, W/2, H*.5-6*K, drift, float(fade))
        d = ImageDraw.Draw(im); ln = 300*K*out((t-.15)/1.3); y0 = H*.5+82*K*drift; q = float(fade*smooth(t/.4))
        ink = tuple(int(p+(c-p)*q) for p, c in zip((8, 16, 28), (214, 170, 92)))
        if ln > 14*K:
            for s in (-1, 1): d.polygon([(W/2+s*14*K, y0-1.2*K), (W/2+s*14*K, y0+1.2*K), (W/2+s*ln, y0)], fill=ink)
        e = 7*K*float(out(t/.5)); d.polygon([(W/2, y0-e), (W/2+e, y0), (W/2, y0+e), (W/2-e, y0)], fill=ink)
        yield im

def frames_exzel(K, n):
    W, H = 1920*K, 1080*K
    art = Image.open(ROOT/'Art/Exzel/Vale.png').convert('RGB').resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(2*K))
    y, x = np.mgrid[0:H, 0:W].astype('f'); vig = np.clip(1.05-.75*np.hypot((x/W-.5)*1.5, (y/H-.47)*1.35), 0, 1)[..., None]
    back = np.array(art).astype('f')*vig*.62
    LW, LH = 1240*K, 620*K
    logo = Image.open(next(ROOT.glob('Logotipo EXZEL*.png'))).convert('RGBA').resize((LW, LH), Image.LANCZOS)
    arr = np.array(logo).astype('f'); a = arr[..., 3]; cyan = arr[..., 2] > arr[..., 0]+20
    ly, lx = np.mgrid[-LH//2:LH//2, -LW//2:LW//2].astype('f')/(LW/900); r = np.hypot(lx, ly); ang = np.abs(np.arctan2(lx, -ly))
    rgb = logo.convert('RGB'); rng = np.random.default_rng(5); sp = rng.uniform(size=(190, 4))
    sh = Image.fromarray(a.astype('u1')).filter(ImageFilter.GaussianBlur(14*K))
    black = np.array((2, 4, 9), 'f')
    for i in range(n):
        t = i/FPS; f = float(smooth((t-.05)/2.2)); im = Image.fromarray(np.clip(black+(back-black)*f, 0, 255).astype('u1'))
        k = 1.0+.05*float(1-out(t/1.6))+.004*t; cy = H*.485
        arc = t*5.2; rev = np.where(cyan, smooth((arc-ang)*4), smooth((t+.10)*4.2-r/330))
        m = Image.fromarray(np.clip(a*rev, 0, 255).astype('u1'))
        place(im, (0, 3, 9), sh, W/2, cy+10*K, k, float(.8*smooth(t/.5)))
        place(im, rgb, m, W/2, cy, k)
        shine = np.exp(-((lx+ly*.38+560-(t-1.5)*620)/44)**2)*.75+np.exp(-(t/.32)**2)*.85
        place(im, (255, 238, 190), Image.fromarray(np.clip(a*rev*shine, 0, 255).astype('u1')), W/2, cy, k)
        # The blow and its sparks, on a small sheet that is blurred and added.
        g = Image.new('RGB', (W//(2*K), H//(2*K))); d = ImageDraw.Draw(g); gw, gh = g.size
        v = int(255*np.exp(-(t/.26)**2))
        if v > 1:
            d.ellipse((gw*.5-330, gh*.485-3, gw*.5+330, gh*.485+3), fill=(v, v, int(v*.8))); d.ellipse((gw*.5-40, gh*.485-40, gw*.5+40, gh*.485+40), fill=(v, v, v))
        for q, b, c, z in sp:
            age = t-b*.5
            if 0 < age < 1.6+2.4*z:
                e = (1-np.exp(-age*2.1))*(90+300*c); u = max(0., 1-age/(1.6+2.4*z)); s = .6+1.3*z
                px, py = gw*.5+np.cos(q*6.283)*e*1.25, gh*.485+np.sin(q*6.283)*e*.62+age*age*3-age*7
                d.ellipse((px-s, py-s, px+s, py+s), fill=(int(255*u), int(205*u), int(110*u)))
        g = ImageChops.add(g, g.filter(ImageFilter.GaussianBlur(9)))
        if v > 6: g = ImageChops.add(g, g.filter(ImageFilter.GaussianBlur(60)))
        im = ImageChops.add(im, g.resize((W, H), Image.BICUBIC))
        close = float(1-smooth((t-(n/FPS-1.15))/1.05))
        yield im if close >= 1 else im.point(lambda p: int(p*close))

def frames_black(K, n):
    W, H = 1920*K, 1080*K
    for _ in range(n): yield Image.new('RGB', (W, H), (0, 0, 0))

def segment(job):
    k, (start, length, what, *more), K, takes, file = job
    W, H = 1920*K, 1080*K; first, n = round(start*FPS), round((start+length)*FPS)-round(start*FPS)
    enc = subprocess.Popen([FF, '-loglevel', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-', '-vf', 'scale=out_color_matrix=bt709:out_range=tv',
        '-c:v', 'libx264', '-preset', 'medium', '-crf', '16', '-threads', '4', '-pix_fmt', 'yuv420p', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-colorspace', 'bt709', '-video_track_timescale', '15360', file], stdin=subprocess.PIPE)
    dec = None
    if what[0] == '*': source = {'*claude': frames_claude, '*salceda': frames_salceda, '*exzel': frames_exzel, '*frase': frames_black, '*preto': frames_black}[what](K, n)
    else:
        at, (g, c, s) = more; tall = round(W*1608/3840/2)*2
        dec = subprocess.Popen([FF, '-loglevel', 'error', '-ss', f'{at:.4f}', '-i', f'{takes}/t-{what}.mp4', '-frames:v', str(n), '-vf',
            f'scale={W}:{tall}:flags=lanczos:in_color_matrix=bt709:in_range=tv,format=gbrp,eq=gamma={g}:contrast={c}:saturation={s}:gamma_weight=.8,format=rgb24,pad={W}:{H}:0:(oh-ih)/2', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], stdout=subprocess.PIPE)
        def shots():
            for _ in range(n):
                raw = dec.stdout.read(W*H*3)
                if len(raw) < W*H*3: raise RuntimeError(f'{what}: a tomada acaba antes do corte')
                yield Image.frombuffer('RGB', (W, H), raw, 'raw', 'RGB', 0, 1).copy()
        source = shots()
    lines = [(a, b, spaced(w, 104 if what == '*frase' else 58, .05, K)) for a, b, w in WORDS if a < start+length and b > start]
    soft = [m.filter(ImageFilter.GaussianBlur(7*K)) for _, _, m in lines]
    # A dusk under the words, over the foot of the picture.
    dusk = Image.fromarray((np.repeat(smooth((np.arange(H)/H-.56)/.24)[:, None], W, 1)*175).astype('u1')) if lines else None
    for i, im in enumerate(source):
        t = (first+i)/FPS
        for (a, b, m), s in zip(lines, soft):
            if what == '*frase':        # slammed on the blow, then sinking away from us
                q = float(smooth((t-a+.04)/.08)*(1-smooth((t-b+.22)/.2))); y = H*.5; z = 1+.16*float(np.exp(-(t-a)*14))-.018*(t-a)
            else: q = float(smooth((t-a)/.35)*(1-smooth((t-b+.35)/.35))); y = H*.765; z = 1+.010*(t-a)
            if q > 0:
                if what != '*frase':
                    im.paste((0, 0, 0), (0, 0), dusk.point(lambda p, q=q: int(p*q)))
                    place(im, (0, 0, 0), s, W/2, y+2*K, z, q); place(im, (0, 0, 0), s, W/2, y+2*K, z, q*.6)
                place(im, (246, 238, 222), m, W/2, y, z, q)
        enc.stdin.write(im.tobytes())
    enc.stdin.close(); code = enc.wait()
    if dec: dec.stdout.close(); dec.wait()
    if code: raise RuntimeError(file)
    return file

def sound(music, target):
    def read(p):
        with wave.open(str(p)) as f:
            assert f.getsampwidth() == 2; x = np.frombuffer(f.readframes(f.getnframes()), '<i2').reshape(-1, f.getnchannels())/32768; rate = f.getframerate()
        if x.shape[1] == 1: x = np.repeat(x, 2, 1)
        x = x[:, :2]
        if rate != R: q = np.arange(int(len(x)*R/rate))*rate/R; x = np.stack([np.interp(q, np.arange(len(x)), x[:, c]) for c in (0, 1)], 1)
        return x
    n = int(END*R); mix = np.zeros((n, 2)); m = read(music)[:n]; mix[:len(m)] = m*.88
    for t, what, at, length, gain in VOICES:
        x = read(ROOT/f'Builds/Teaser/sons/t-{what}.wav')[int(at*R):int((at+length)*R)].copy(); assert len(x) > length*R*.95, f'{what}: som curto'
        e = np.minimum(1, np.minimum(np.arange(len(x))/(.008*R), (len(x)-np.arange(len(x)))/(.25*R))); i = int(t*R); x *= e[:, None]*gain*.30/np.quantile(abs(x), .999); x = x[:n-i]; mix[i:i+len(x)] += x
    assert np.isfinite(mix).all()
    mix = np.tanh(mix*1.05); mix *= .84/abs(mix).max()
    with wave.open(target, 'wb') as f: f.setparams((2, 2, R, 0, 'NONE', '')); f.writeframes((mix*32767).astype('<i2').tobytes())

if __name__ == '__main__':
    takes, music, final = sys.argv[1:4]
    if sys.argv[4:5] == ['som']:
        new = final[:-4]+'-novo.mp4'; sound(music, final+'.wav')
        subprocess.run([FF, '-loglevel', 'error', '-y', '-i', final, '-i', final+'.wav', '-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-c:a', 'aac', '-b:a', '320k', '-shortest', '-movflags', '+faststart', new], check=True)
        os.remove(final+'.wav'); os.replace(new, final); sys.exit()
    K = int(sys.argv[4]) if len(sys.argv) > 4 else 1
    span = tuple(map(float, sys.argv[5:7])) if len(sys.argv) > 6 else None
    cuts = [c for c in CUTS if span is None or c[0] < span[1] and c[0]+c[1] > span[0]]
    with tempfile.TemporaryDirectory(dir=os.path.dirname(os.path.abspath(final))) as tmp:
        jobs = [(k, c, K, takes, f'{tmp}/{k:02d}.mp4') for k, c in enumerate(cuts)]
        with ProcessPoolExecutor(8 if K == 1 else 5) as pool: files = list(pool.map(segment, jobs))
        Path(tmp, 'l.txt').write_text(''.join(f"file '{os.path.basename(f)}'\n" for f in files)); sound(music, f'{tmp}/s.wav')
        subprocess.run([FF, '-loglevel', 'error', '-y', '-f', 'concat', '-i', f'{tmp}/l.txt', '-ss', f'{cuts[0][0]}', '-i', f'{tmp}/s.wav', '-map', '0:v', '-map', '1:a', '-c:v', 'copy',
            '-c:a', 'aac', '-b:a', '320k', '-shortest', '-movflags', '+faststart', '-metadata', 'title=Exzel — Teaser', final], check=True)

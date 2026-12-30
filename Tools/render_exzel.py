"""Render the EXZEL opening from the original transparent logo and painted valley."""
from pathlib import Path
import subprocess, wave
import numpy as np
from PIL import Image, ImageFilter, ImageDraw, ImageChops
from imageio_ffmpeg import get_ffmpeg_exe

root = Path(__file__).resolve().parents[1]
assets = root / 'Zeldexile/Assets'
out = root / 'Builds'
fps, duration = 30, 6
t = np.arange(48000*duration)/48000
sound = np.zeros_like(t)
for start, freq, amp in [(0,110,.12),(.2,165,.1),(.4,440,.11),(.85,659.25,.09),
                         (1.3,880,.08),(1.85,987.77,.065),(2.35,73.416,.22),
                         (2.36,146.83,.13),(2.42,220,.12),(2.55,293.66,.1),
                         (2.7,369.99,.09),(3,440,.09),(3.4,587.33,.08),
                         (3.65,880,.06),(3.9,1174.66,.04),(4.2,1318.51,.025)]:
    u = np.maximum(t-start,0)
    phase = 2*np.pi*freq*u
    sound += amp*(np.sin(phase)+.36*np.sin(phase*1.003)+.17*np.sin(phase*2.01))*(1-np.exp(-u*(90 if freq>350 else 7)))*np.exp(-u*(1.5 if freq>350 else .55))
sound *= np.clip((duration-t)/1.3,0,1)**2
with wave.open(str(out/'exzel.wav'),'wb') as f:
    f.setparams((1,2,48000,0,'NONE',''))
    f.writeframes((sound*32000).astype('<i2').tobytes())

# Pixels for each unit of the 1600 x 900 the scene is composed in: the logo is 1774 wide, so 2 shows all of it on a 4K screen.
K = 2
W,H = 1600*K,900*K
bg = Image.open(root/'Art/Exzel/Vale.png').convert('RGB').resize((W,H),Image.Resampling.LANCZOS)
logo = Image.open(next(root.glob('Logotipo EXZEL*.png'))).convert('RGBA').resize((900*K,450*K),Image.Resampling.LANCZOS)
y,x = np.mgrid[-225*K:225*K,-450*K:450*K].astype('f')/K
r = np.hypot(x,y)
angle = np.abs(np.arctan2(x,-y))
a = np.array(logo)[:,:,3].astype('f')
cyan = np.array(logo)[:,:,2].astype('f') > np.array(logo)[:,:,0].astype('f')+20
shadow = logo.getchannel('A').filter(ImageFilter.GaussianBlur(13*K))
def smooth(v):
    z = np.clip(v,0,1)
    return z*z*(3-2*z)
def mask(v):
    return Image.fromarray(np.clip(v,0,255).astype('uint8'))
proc = subprocess.Popen([get_ffmpeg_exe(),'-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r','30','-i','-','-i',str(out/'exzel.wav'),'-c:v','libx264','-profile:v','baseline','-vf','scale=out_color_matrix=bt709','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-crf','15','-pix_fmt','yuv420p','-c:a','aac','-movflags','+faststart',str(assets/'StreamingAssets/Exzel.mp4')],stdin=subprocess.PIPE)
rng = np.random.default_rng(42)
sparks = rng.uniform(size=(125,3))
for i in range(fps*duration):
    s = i/fps
    rise = smooth((s-3)/2.3)
    cy = round((443-151*rise)*K)
    frame = Image.blend(Image.new('RGB',bg.size,(1,6,14)),bg,float(smooth((s-.8)/3.95)))
    box = (350*K,cy-225*K,1250*K,cy+225*K)
    layer = frame.crop(box)
    arc = (s-.3)*2.15
    reveal = np.where(cyan,smooth((arc-angle)*4),smooth((s-1.56)*1.55-r/530))
    layer.paste((0,6,15),(0,9*K,900*K,459*K),shadow.point(lambda p:p*.86*smooth((s-1.55)/.9)))
    layer.paste(logo,(0,0),mask(a*reveal))
    fx = Image.new('RGB',logo.size)
    ring = np.exp(-((r-198)/4)**2)*np.exp(-((angle-arc)/.38)**2)
    shine = np.exp(-((x+y*.38+560-(s-2.95)*830)/49)**2)
    fx.paste((255,228,154),(0,0,900*K,450*K),mask(a*(shine*.82+np.maximum(0,1-abs(s-2.43)*3)*.5)))
    fx.paste((104,255,255),(0,0,900*K,450*K),mask(ring*255))
    frame.paste(ImageChops.add(layer,ImageChops.add(fx,fx.filter(ImageFilter.GaussianBlur(9*K)))),box)
    glow = Image.new('RGB',(800,450))
    draw = ImageDraw.Draw(glow)
    for q,b,c in sparks:
        age = s-2.36-b*.6
        if 0<age<2.6:
            d = (40+age*(240-45*age))*(.4+c)
            px,py = 400+np.cos(q*6.283)*d,221+np.sin(q*6.283)*d*.68-age*24
            v = int(255*(1-age/2.6))
            draw.ellipse((px,py,px+1+c,py+1+c),fill=(v,int(v*.8),v//3))
    v = int(235*np.exp(-((s-2.39)/.19)**2))
    draw.ellipse((310,218,490,224),fill=(v,v,v*2//3))
    draw.ellipse((378,199,422,243),fill=(v,v,v))
    glow = ImageChops.add(glow,glow.filter(ImageFilter.GaussianBlur(12)))
    frame = ImageChops.add(frame,glow.resize(bg.size,Image.Resampling.BICUBIC))
    proc.stdin.write(frame.tobytes())
proc.stdin.close()
assert proc.wait()==0
frame.save(assets/'Zeldexile/Resources/Exzel.png')


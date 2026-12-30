"""Créditos animados do curta. O quadro inclui só a área exposta da película."""
import math
from pathlib import Path
from functools import lru_cache
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops

ROOT = Path(__file__).resolve().parents[3]
FONTS = Path('C:/Windows/Fonts')
FPS = 24


def smooth(x):
    x = max(0., min(1., x))
    return x*x*(3-2*x)


def ease(x):
    return 1-(1-max(0., min(1., x)))**4


def text_mask(line, font, height, tracking=0):
    """A máscara tem duas amostras por pixel mesmo na cópia 4K."""
    f = ImageFont.truetype(str(FONTS / font), height*4)
    gap = tracking*height*4
    w = int(f.getlength(line) + len(line)*max(0,gap) + 8*height)
    out = Image.new('L', (w, height*8))
    d = ImageDraw.Draw(out)
    if not tracking:
        d.text((height*2, height), line, font=f, fill=255)
    else:
        x = height*2
        for char in line:
            d.text((x, height), char, font=f, fill=255)
            x += gap + f.getlength(char)
    return out.crop(out.getbbox())


def stamp(frame, source, alpha, x, y, scale, opacity):
    # Centro em ponto flutuante para não saltar de pixel em pixel na aproximação.
    if opacity <= 0.001 or scale <= 0: return
    w, h = alpha.size
    left, top = math.floor(x - w*scale/2)-1, math.floor(y - h*scale/2)-1
    size = math.ceil(w*scale)+3, math.ceil(h*scale)+3
    affine = (1/scale,0,w/2+(left-x)/scale,0,1/scale,h/2+(top-y)/scale)
    m = alpha.transform(size, Image.Transform.AFFINE, affine, Image.Resampling.BICUBIC)
    if opacity < .999: m = m.point(lambda v: round(v*opacity))
    if isinstance(source, tuple):
        frame.paste(source, (left,top,left+size[0],top+size[1]), m)
    else:
        frame.paste(source.transform(size, Image.Transform.AFFINE, affine, Image.Resampling.BICUBIC), (left,top), m)


@lru_cache(None)
def studio():
    # Sol nascente, estrela dos oito rumos e linhas de água.
    mask = Image.new('L', (370*4, 120*4))
    d = ImageDraw.Draw(mask)
    def xy(x, y): return (round((185+x)*4),round((90+y)*4))
    for r,wd in ((56,6),(62,2)):
        d.arc((xy(-r,-r),xy(r,r)), 184,356, fill=255,width=wd)
    for i in range(-7,8):
        ang = i*math.pi/16
        s,e = 67, (85 if i % 4 == 0 else 76 if i%2 == 0 else 70)
        point = lambda r: xy(math.sin(ang)*r, -math.cos(ang)*r)
        d.line((point(s),point(e)),fill=255,width=4 if i % 2 else 6)
    sts = [(0,-44),(5,-19),(20,-26),(11,-13),(42,-8),(10,-4),(17,5),(5,1),(0,15),
           (-5,1),(-17,5),(-10,-4),(-42,-8),(-11,-13),(-20,-26),(-5,-19)]
    d.polygon([xy(*p) for p in sts], fill=255)
    d.polygon([xy(0,-19),xy(4,-8),xy(0,-2),xy(-4,-8)],fill=0)
    for s in (-1,1):
        for y,width,start in ((0,163,25),(6,108,27),(12,60,14)):
            d.polygon((xy(start*s,y-1),xy(width*s,y),xy(start*s,y+1)),fill=255)
    return mask, text_mask('SALCEDA','pala.ttf',132,.158), text_mask('GAMES','segoeui.ttf',41,.59)


@lru_cache(None)
def credit():
    logo = Image.open(ROOT/'Art/Teaser/claude-logo.png').convert('RGBA')
    return text_mask('Criado totalmente em','segoeui.ttf',48,.075), logo, text_mask('Claude','georgia.ttf',161)


@lru_cache(None)
def title():
    mark = Image.open(next(ROOT.glob('Logotipo EXZEL*.png'))).convert('RGBA')
    alpha = mark.getchannel('A')
    w, h = mark.size
    x = (np.arange(w,dtype='f')/w-.5)[None,:]
    y = (np.arange(h,dtype='f')/h-.5)[:,None]
    # Duas frentes de luz percorrem o aro, a partir da ponta da espada.
    angle = np.abs(np.arctan2(x*2,-y))
    blue = np.asarray(mark.getchannel('B'),dtype='f') > np.asarray(mark.getchannel('R'),dtype='f')+12
    arrival = np.where(blue, angle*.32, np.abs(x)*.50+.04)
    return mark.convert('RGB'), alpha, alpha.filter(ImageFilter.GaussianBlur(17)), arrival, x+.20*y


def flecks(frame, second, kind, strength):
    """Partículas em três planos, seguindo a corrente ou partindo do título."""
    if strength < .002: return
    rng = np.random.default_rng(78)
    plate = Image.new('RGB', (960,402))
    pen = ImageDraw.Draw(plate)
    closing = kind == 'exzel'
    for a,b,c,p in rng.uniform(size=(164 if closing else 98,4)):
        if closing:
            age = second - .37*b
            if age < 0: continue
            reach = (1-math.exp(-2*age))*(82+499*c)
            x = 480+math.cos(a*math.tau)*reach
            y = 201+math.sin(a*math.tau)*reach*.45+age*(age*5-12)
            envelope = smooth(age*14)*(1-smooth((age-.2-p*2)/1.5))
        else:
            x = 960*a+second*(p*12-3)+math.sin(1.6*second+c*10)*4
            y = (402*b-(4+14*p)*second)%402
            envelope = (.55+.45*math.sin(second*1.84+c*42))**2
            if 290 < x < 670 and 122 < y < 269: envelope *= .16
        radius = .29+1.48*p**5
        intensity = strength*envelope*(.26+.58*c)
        rgb = (135,227,255) if kind == 'claude' or closing and c<.25 else (255,198,101)
        pen.ellipse((x-radius,y-radius,x+radius,y+radius),fill=tuple(int(v*intensity) for v in rgb))
    if closing and second < .58:
        flash = int(219*math.exp(-((second-.095)/.115)**2))
        pen.ellipse((214,199,746,203),fill=(flash,flash,flash))
        pen.ellipse((445,176,515,226),fill=(flash,flash,int(flash*.76)))
        plate = ImageChops.add(plate,plate.filter(ImageFilter.GaussianBlur(25)))
    plate = ImageChops.add(plate,plate.filter(ImageFilter.GaussianBlur(4.8)))
    frame.paste(ImageChops.add(frame,plate.resize(frame.size,Image.Resampling.BILINEAR)))


def salceda(frame,t,duration):
    W,H = frame.size
    k = W/1920
    sigil, word, small = studio()
    enter = ease((t-.08)/1.12)
    scale = k*(.944+.039*enter+.013*t)
    centre = H*.5+scale*(9+16*(1-enter))
    opacity = smooth(t/.51)*(1-smooth((t-duration+.65)/.59))
    cream, gold = (255,244,212), (249,203,127)
    stamp(frame,gold,sigil,W/2,centre-135*scale,scale/4,opacity)
    m = word
    w,h = m.size
    if t < 1.11:
        x = np.abs(np.linspace(-1,1,w,dtype='f'))
        m = Image.fromarray((np.asarray(m)*np.clip((1.38*enter-x)*3,0,1)).astype('u1'))
    grad = np.array([[252,237,188],[255,251,223],[255,232,178],[222,166,89]],dtype='u1')
    foil = Image.fromarray(grad[:,None,:]).resize((w,h),Image.Resampling.BILINEAR)
    if 1 < t < 3.15:
        v = np.linspace(0,1,w,dtype='f')[None,:]+np.linspace(0,.087,h,dtype='f')[:,None]
        light = np.exp(-((v-(t-1.25)*.75)/.044)**2)
        foil.paste(cream,(0,0,w,h),Image.fromarray((light*216).astype('u1')))
    stamp(frame,foil,m,W/2,centre,scale/4,opacity)
    show = opacity*smooth((t-.43)/.59)
    stamp(frame,cream,small,W/2,centre+111*scale,scale/4,show)
    d = ImageDraw.Draw(frame)
    for sign in (-1,1):
        base = int(W/2+sign*158*scale)
        edge = int(base+sign*142*scale*ease((t-.4)/.81))
        y = int(centre+111*scale)
        if abs(edge-base)>5:
            tint = tuple(int(v*show+q*(1-show)) for v,q in zip(gold,frame.getpixel((base,y))))
            d.polygon(((base,y-k),(edge,y),(base,y+k)), tint)
    flecks(frame,t,'salceda',opacity)


def claude(frame,t,duration):
    W,H = frame.size
    top,logo,name = credit()
    enter = ease(t/.93)
    k = W/1920*(.972+.013*t)
    mid = H*.5+44*k
    reveal = smooth(t/.38)*(1-smooth((t-duration+.58)/.47))
    stamp(frame,(251,237,214),top,W/2,H*.5-(104-13*(1-enter))*k,k/4,reveal)
    side = 154
    total = side+36+name.width/4
    x = W/2-k*total/2
    mark = logo.getchannel('A')
    # A arte enviada se acomoda à esquerda da assinatura, na cor original.
    stamp(frame,logo.convert('RGB'),mark,x+side*k/2,mid,k*side/mark.width*(.66+.34*enter),reveal)
    stamp(frame,(255,247,232),name,x+k*(total-name.width/8),mid+18*(1-enter)*k,k/4,reveal*smooth((t-.16)/.43))
    flecks(frame,t,'claude',reveal*.69)


def exzel(frame,t,duration):
    W,H = frame.size
    art,mask,shadow,when,diag = title()
    size = W*.623/art.width*(1+.079*(1-ease(t/1.55))+.005*t)
    a = np.asarray(mask,dtype='f')
    if t < 1.25: a = a*np.clip((t+.04-when)*5.8,0,1)
    stamp(frame,(3,8,18),shadow,W/2,H*.51,size,.92*smooth(t/.58))
    stamp(frame,art,Image.fromarray(a.astype('u1')),W/2,H/2,size,1.)
    if t < .65 or 1.2 < t < 3.7:
        glint = .79*np.exp(-((diag+.68-(t-1.38)*.67)/.032)**2)+.68*math.exp(-(t/.26)**2)
        stamp(frame,(255,246,204),Image.fromarray(np.clip(a*glint,0,255).astype('u1')),W/2,H/2,size,1.)
    flecks(frame,t,'exzel',.98)

"""As assinaturas de Salceda Games e Claude e o título deste filme."""
import math
from pathlib import Path
import sys
from functools import lru_cache
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
sys.path.insert(0,str(Path(__file__).resolve().parent.parent/'Margens'))
from letreiros import stamp, title, text_mask, flecks, smooth, ease, claude, salceda, ROOT, FPS
sys.path.pop(0)


@lru_cache(None)
def aviso_gameplay(width,height):
    """Faixa transparente da abertura, posicionada dentro do quadro de cada formato."""
    vertical = height > width
    scale = 1 if vertical else width//1920
    h = 360 if vertical else 138*scale
    cx = 515 if vertical else width//2
    cy = h//2
    top = 1400-cy if vertical else height-h
    mask = text_mask('Cenas 100% em gameplay','seguisb.ttf',52 if vertical else 42,.022)
    w = round(mask.width*scale/4)
    mask = mask.resize((w,round(mask.height*scale/4)),Image.Resampling.LANCZOS)
    pos = cx-w//2, cy-mask.height//2
    layer = Image.new('RGBA',(width,h))
    if vertical:
        # Suavizar a luz da caverna só atrás das letras.
        y,x = np.ogrid[:h,:width]
        shade = 158*np.exp(-((x-cx)/(w*.62))**6-((y-cy)/84)**2)
        layer.putalpha(Image.fromarray(shade.astype('uint8')))
        shadow = Image.new('L',layer.size)
        shadow.paste(mask,(pos[0],pos[1]+3))
        for radius in (7,2):
            ink = Image.new('RGBA',layer.size)
            ink.putalpha(shadow.filter(ImageFilter.GaussianBlur(radius)))
            layer.alpha_composite(ink)
    # O mesmo losango e filete de ouro do título.
    deco = Image.new('RGBA',(width*2,h*2))
    d = ImageDraw.Draw(deco)
    for side in (-1,1):
        x = cx+side*(w/2+24*scale)
        def p(dx,dy):
            return (round(2*(x+side*scale*dx)),round(2*(cy-2*scale+scale*dy)))
        d.polygon([p(-5,0),p(0,-5),p(5,0),p(0,5)],fill=(249,195,106,255))
        d.polygon([p(11,-1.2),p(53 if vertical else 93,0),p(11,1.2)],fill=(249,195,106,240))
    layer.alpha_composite(deco.resize(layer.size,Image.Resampling.LANCZOS))
    word = Image.new('RGBA',mask.size,(255,241,213))
    word.putalpha(mask)
    layer.alpha_composite(word,pos)
    return layer,top


@lru_cache(None)
def legenda():
    return text_mask('EM BREVE','pala.ttf',47,.38)


def exzel(frame,t,duration):
    w,h=frame.size
    k=w/1920
    art,mask,shadow,when,diag=title()
    scale=w*.546/art.width*(1+.23*(1-ease(t/1.2))+.008*t)
    cx,cy=w*.5,h*.432+12*k*(1-ease(t/1.4))
    a=np.asarray(mask,dtype='f')
    if t<1.15: a=a*np.clip((t*1.3+.13-when)*5.8,0,1)
    stamp(frame,(12,3,9),shadow,cx,cy,scale,.95*smooth((.2+t)/.55))
    stamp(frame,art,Image.fromarray(a.astype('u1')),cx,cy,scale,1)
    if t<.6 or 1<t<3.3:
        glint=.81*np.exp(-((diag+.69-(t-1.12)*.66)/.039)**2)+.88*math.exp(-(t/.23)**2)
        stamp(frame,(255,242,195),Image.fromarray(np.clip(a*glint,0,255).astype('u1')),cx,cy,scale,1)
    flecks(frame,t,'exzel',.98)
    opacity=smooth((t-.61)/.65)
    if opacity>0:
        sub=legenda()
        y=h*.843+14*k*(1-opacity)
        q=k/4*(1+.019*t)
        stamp(frame,(17,4,4),sub,cx,y+2*k,q,opacity)
        stamp(frame,(255,235,184),sub,cx,y,q,opacity)
        d=ImageDraw.Draw(frame)
        for side in [-1,1]:
            x=cx+side*(sub.width*q*.5+32*k)
            left=x+side*k*11
            edge=left+side*162*k*ease((t-.65)/1.04)
            tint=tuple(round(u*opacity+v*(1-opacity)) for u,v in zip((255,198,103),frame.getpixel((int(x),int(y)))))
            d.polygon([(x,y-5*k),(x+5*k,y),(x,y+5*k),(x-5*k,y)], fill=tint)
            d.polygon([(left,y-1.2*k),(left,y+1.2*k),(edge,y)],fill=tint)

"""Build the game icon from the EXZEL logo: its gold Z and sword over the magic ring.

Usage: python Tools/make_icon.py [preview.png]
Writes Assets/Zeldexile/Icone/exzel_<size>.png, one picture per size Windows asks for. Below 64 px the runes would
only be noise, so those sizes get a plain bright ring and a larger Z.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Zeldexile/Assets/Zeldexile/Icone'
LOGO = Image.open(next(ROOT.glob('Logotipo EXZEL*.png'))).convert('RGBA')
CX, CY = 888, 443  # centre of the ring in the logo
N = 1024

Z = [(742,282),(780,289),(800,290),(1000,290),(1060,287),(1119,279),(1108,293),(1095,308),(1072,327),(1040,360),(960,457),
     (940,480),(913,510),(870,558),(960,558),(1007,548),(1040,527),(1057,508),(1072,486),(1066,530),(1064,570),(1070,623),(1020,610),
     (960,602),(880,602),(840,608),(800,623),(760,645),(720,673),(672,710),(720,637),(753,587),(780,540),(820,492),(870,428),
     (920,378),(960,330),(920,329),(873,332),(840,338),(807,358),(780,383),(768,405),(776,327),(772,312)]
SWORD = [[(888,3),(905,55),(918,110),(936,147),(914,158),(910,200),(917,235),(933,257),(914,275),(912,300),(866,300),(864,275),
          (844,257),(860,235),(867,200),(864,158),(838,147),(858,110),(871,55)],
         [(868,300),(912,300),(912,605),(868,605)],
         [(867,598),(912,598),(918,630),(946,656),(922,680),(912,740),(889,884),(867,740),(855,680),(833,656),(860,630)]]


def bare_blade():
    """The logo with the blade drawn through where its own Z crosses, so a Z of another size can cover it."""
    c = LOGO.copy()
    c.paste(LOGO.crop((868, 340, 912, 366)).resize((44, 325), Image.Resampling.BICUBIC), (868, 283))
    return c


def cut(polygons, side, source=LOGO):
    """The logo inside some polygons, centred on the ring, as a square of side px."""
    k = 4
    m = Image.new('L', (LOGO.width * k, LOGO.height * k))
    for p in polygons:
        ImageDraw.Draw(m).polygon([(x * k, y * k) for x, y in p], fill=255)
    m = ImageChops.multiply(m.resize(LOGO.size, Image.Resampling.LANCZOS), LOGO.getchannel('A'))
    piece = source.copy()
    piece.putalpha(m)
    h = 450
    return piece.crop((CX - h, CY - h, CX + h, CY + h)).resize((side, side), Image.Resampling.LANCZOS)


def centred(piece, dy=0):
    c = Image.new('RGBA', (N, N))
    o = (N - piece.width) // 2
    c.paste(piece, (o, o + dy))
    return c


def rim(layer, width, colour, blur=1.2):
    a = layer.getchannel('A').filter(ImageFilter.GaussianBlur(width / 2)).point(lambda v: min(255, v * 6))
    s = Image.new('RGBA', layer.size, colour)
    s.putalpha(a.filter(ImageFilter.GaussianBlur(blur)))
    return s


def disc(radius):
    """Deep teal night, lit from the middle, like the opening sky."""
    y, x = np.mgrid[0:N, 0:N].astype('f') - N / 2 + 0.5
    r = np.hypot(x, y) / radius
    t = np.clip(r, 0, 1)[..., None]
    c = np.array([26, 132, 146]) * (1 - t) ** 1.6 + np.array([5, 34, 56]) * (1 - (1 - t) ** 1.6)
    c = c * (1.05 - 0.3 * (y / radius)[..., None])
    a = np.clip((1 - r) * radius + 0.5, 0, 1)[..., None] * 255
    return Image.fromarray(np.clip(np.concatenate([c, a], 2), 0, 255).astype('uint8'), 'RGBA')


def ring(scale):
    """The whole ring, rebuilt from the arc at its upper right that no letter covers.

    The arc ends on the middle of a spark and is mirrored back and forth, so the twelve pieces meet without a seam.
    """
    src = np.array(LOGO).astype('f')
    y, x = np.mgrid[0:N, 0:N].astype('f') - N / 2 + 0.5
    r = np.hypot(x, y) / scale
    step = np.pi / 6
    a = np.radians(22.7) + step - np.abs(np.mod(np.arctan2(x, -y), 2 * step) - step)
    u = np.clip(CX + r * np.sin(a), 0, LOGO.width - 2)
    v = np.clip(CY - r * np.cos(a), 0, LOGO.height - 2)
    iu, iv = u.astype(int), v.astype(int)
    fu, fv = (u - iu)[..., None], (v - iv)[..., None]
    p = src.copy()
    p[..., :3] *= src[..., 3:] / 255
    s = (p[iv, iu] * (1 - fu) + p[iv, iu + 1] * fu) * (1 - fv) + (p[iv + 1, iu] * (1 - fu) + p[iv + 1, iu + 1] * fu) * fv
    s[(r < 322) | (r > 452)] = 0
    alpha = np.maximum(s[..., 3:], 1)
    s[..., :3] = s[..., :3] / alpha * 255
    return Image.fromarray(np.clip(s, 0, 255).astype('uint8'), 'RGBA')


def plain_ring(radius, width):
    k = 2
    m = Image.new('L', (N * k, N * k))
    o, i = N / 2 * k, (radius - width) * k
    d = ImageDraw.Draw(m)
    d.ellipse((o - radius * k, o - radius * k, o + radius * k, o + radius * k), fill=255)
    d.ellipse((o - i, o - i, o + i, o + i), fill=0)
    c = Image.new('RGBA', (N, N), (38, 226, 232, 255))
    c.putalpha(m.resize((N, N), Image.Resampling.LANCZOS))
    return c


def glow(layer, radius, gain, colour=(60, 240, 250)):
    g = Image.new('RGBA', layer.size, colour + (0,))
    g.putalpha(layer.getchannel('A').filter(ImageFilter.GaussianBlur(radius)).point(lambda v: min(255, int(v * gain))))
    return g


def stack(*layers):
    c = Image.new('RGBA', (N, N))
    for l in layers:
        c.alpha_composite(l)
    return c


def large():
    k = 1.10
    base, band = disc(395 * k), ring(k)
    sword, z = centred(cut(SWORD, round(900 * 1.145), bare_blade())), centred(cut([Z], round(900 * 1.52)), -26)
    return stack(base, band, glow(z, 46, 0.75), rim(sword, 14, (2, 16, 26, 255)), sword, rim(z, 22, (2, 14, 24, 255)), z)


def small():
    z = centred(cut([Z], round(900 * 2.02)), -44)
    edge = plain_ring(506, 62)
    return stack(disc(504), edge, glow(z, 60, 0.6), rim(z, 44, (2, 14, 24, 255)), z)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    big, little = large(), small()
    sizes = [1024, 512, 256, 128, 64, 48, 32, 16]
    made = []
    for s in sizes:
        pic = (big if s >= 64 else little).resize((s, s), Image.Resampling.LANCZOS)
        if s <= 48:
            pic = pic.filter(ImageFilter.UnsharpMask(0.6, 70, 0))
        pic.save(OUT / f'exzel_{s}.png')
        made.append(pic)
    if len(sys.argv) > 1:
        sheet = Image.new('RGB', (1500, 1100), (32, 32, 36))
        ImageDraw.Draw(sheet).rectangle((0, 620, 1500, 1100), fill=(236, 238, 242))
        sheet.paste(made[1], (20, 40), made[1])
        sheet.paste(made[2], (560, 40), made[2])
        x = 560
        for p in made[3:]:
            sheet.paste(p, (x, 330), p)
            sheet.paste(p, (x, 660), p)
            q = p.resize((p.width * 3, p.height * 3), Image.Resampling.NEAREST) if p.width < 64 else p
            if p.width < 64:
                sheet.paste(q, (x - 540, 860), q)
            x += p.width + 110
        sheet.save(sys.argv[1])


main()

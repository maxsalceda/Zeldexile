"""Trilha do teaser, "Lua de Sangue": uma peça só, composta e sintetizada aqui, sem amostras nem arquivos de terceiros.

120 batidas por minuto. O pulso das cordas começa no primeiro quadro e só cala duas vezes, um instante antes das duas maiores entradas. Uma melodia só (ré, lá... sol, fá):
insinuada na abertura, cantada no vale, inteira na caçada, um tom acima na metade dela, sozinha numa voz no silêncio, e com tudo no clímax, que se resolve em mi maior no nome.
Uso: python trilha.py saida.wav [pasta dos naipes]
"""
import sys, wave
from concurrent.futures import ProcessPoolExecutor
from functools import lru_cache
from pathlib import Path
from instrumentos import *
from corte import *

# how loud each family is where it plays (dB, weighted for the ear), how much goes to the hall
STEMS = {'motor': (-21, .12), 'arco': (-20, .28), 'cordas': (-18.5, .45), 'violino': (-13, .40), 'coro': (-16, .55), 'metais': (-15, .40), 'braam': (-18, .35), 'tambor': (-15.5, .28), 'caixa': (-20, .35),
         'ferro': (-32, .2), 'sino': (-23, .60), 'grave': (-18, .08), 'ar': (-24, .35), 'efeito': (-25, .30)}
bus.update({k: np.zeros((N, 2)) for k in STEMS})
VAR = [0]
@lru_cache(None)
def spic(m, d, v): return bowed(m, d, VIOLIN, 5, .006, .07, 0, 7000, .08, 0, .7, 1.4)
@lru_cache(None)
def side(v): return snare()

def pulse(t, bars, root, c, up, up2=None, motor=0., high=False):
    """The engine: sixteenths that never stop, root and fifth below, the chord turning above. It grows from up to up2."""
    n = int(bars*16); up2 = up if up2 is None else up2; a, b, d_ = c
    for s in range(n):
        g = up+(up2-up)*s/n; w = t+s*B/4; q = s % 16; VAR[0] += 1; v = VAR[0] % 3
        lo = root+24 if root < 31 else root+12
        put('arco', spic((lo, lo, lo+12, lo, lo, lo+12, lo, lo+7)[q % 8], .08, v), w, (1. if q % 8 in (0, 3, 6) else .55)*g, -.35)
        if high: put('arco', spic((a, b, d_, b, a, b, d_, b)[q % 8]+12, .08, v), w, (.8 if q % 4 == 0 else .45)*g, .4)
        if motor: put('motor', chug(root+12 if root < 38 else root, .11, q in (0, 3, 6, 8, 11, 14)), w, (1. if q in (0, 3, 6, 8, 11, 14) else .4)*motor*g)
def pad(t, d, root, c, g, a=.25, r=.9, bright=5000, voice=0.):
    for m in (root+12 if root < 34 else root, *c, c[0]+12): put('cordas', bowed(m, d, VIOLIN, 5, a, r, .22, bright, .02), t, g/2.2)
    if voice:
        for m in (c[0], c[1], c[2], c[0]+12): put('coro', bowed(m, d, MALE if m < 60 else VOICE, 6, a, r, .28, 6500, .012, .15, .8, .6), t, voice/2)
def sing(tune, t, up=1., strings=1., low=0., brass=0., voice=0., top=0., a=.04):
    """The one melody: who sings it says where in the story we are. Notes overlap: a phrase, not steps."""
    for b, m, l in tune:
        d = l*B; w = t+b*B
        if strings: put('violino', bowed(m, d, VIOLIN, 9, a, .30, .34, 9500, .035, .22, .4, .7), w, strings*up)
        if low: put('violino', bowed(m-12, d, VIOLIN, 7, a, .30, .32, 7000, .035, .22, .4, .6), w, low*up)
        if top: put('violino', bowed(m+12, d, VIOLIN, 8, a, .30, .34, 11000, .04, .2, .3, .8), w, top*up)
        if brass:
            put('metais', horn(m-12, d, 1.02, 5, .04), w, brass*up)
            if top: put('metais', horn(m-24, d, 1.05, 4, .04), w, .8*brass*up)
        if voice:
            for q, s in ((0, VOICE), (-12, MALE)): put('coro', bowed(m+q, d, s, 8, .06, .30, .28, 6500, .01, .15, .8, .7), w, voice*up)
def big(t, g=1., deep=2.6):
    """The floor under a downbeat."""
    put('tambor', one(BIG), t, 1.1*g); put('tambor', one(BIG), t+.009, .8*g); put('tambor', one(MID), t, .6*g); put('grave', boom(deep, 38), t, g)
def crash(t, g=1., d=3.2):
    n = int(d*R); u = np.arange(n)/R; put('caixa', band(rng.normal(size=(n, 2)), 3000, 11000)*(np.exp(-u*2.2)*.6+np.exp(-u*14))[:, None]*env(n, .001, .8)[:, None], t, .55*g)
def groove(t, bars, up, kind, up2=None):
    """walk: heart; half: the backbeat on three, wide; drive: two and four; glory: every beat struck, sixteenths over it."""
    up2 = up if up2 is None else up2; n = int(bars*16)
    for s in range(n):
        q = s % 16; w = t+s*B/4; h = rng.normal(0, .002); g = up+(up2-up)*s/n
        hits = {'walk': {0: 1., 3: .5}, 'half': {0: 1., 3: .55, 6: .7, 11: .5, 14: .7}, 'drive': {0: 1., 3: .6, 6: .8, 8: .6, 11: .8, 14: .7}, 'glory': {0: 1.1, 3: .5, 4: .7, 6: .6, 8: .9, 11: .6, 12: .7, 14: .7}}[kind]
        if q in hits: put('tambor', one(BIG), w+h, hits[q]*g)
        back = {'walk': (), 'half': (8,), 'drive': (4, 12), 'glory': (4, 12)}[kind]
        if q in back: put('caixa', side(q % 3), w, g*(1.15 if kind == 'half' else .9)); put('tambor', one(MID), w, .9*g)
        elif kind != 'walk': put('tambor', one(TOP), w+h, (.30 if q % 2 else .20)*g*(1.3 if kind == 'glory' else 1)); put('ferro', tick(5200), w, .5*g)
def fill(a, b, g=1.):
    n = round((b-a)/(B/4))
    for k in range(n): u = (k+1)/n; put('tambor', one(TOP if u < .45 else MID if u < .8 else BIG), a+k*B/4, g*(.35+.65*u)); put('caixa', side(k % 3), a+k*B/4, g*.55*u)
def swell(a, b, c, g=1.):
    """What pulls into a downbeat: the chord itself leaning forward, with air over it."""
    put('ar', rise(b-a, 8000), a, .8*g); d = b-a
    for m in c:
        x = bowed(m, d-.02, VIOLIN, 6, d*.95, .02, .3, 9000, .05); u = np.linspace(0, 1, len(x)); put('cordas', x*(u**1.6)[:, None], a, 1.1*g)
        x = bowed(m, d-.02, VOICE if m > 59 else MALE, 5, d*.95, .02, .3, 6500, .02); put('coro', x*(np.linspace(0, 1, len(x))**1.6)[:, None], a, .8*g)
def blow(t, m=26, d=2.4, g=1.): put('braam', braam(m, d), t, g)

# (root, chord).  First D minor: Dm Bb F C;  then a tone higher
D, Bb, F, C, Gm = (26, (62, 65, 69)), (34, (62, 65, 70)), (29, (60, 65, 69)), (36, (60, 64, 67)), (31, (62, 67, 70))
Em, C2, G2, D2, B2 = (28, (59, 64, 67)), (36, (60, 64, 67)), (31, (59, 62, 67)), (26, (62, 66, 69)), (35, (59, 63, 66)); E, A2 = (28, (59, 64, 68)), (33, (61, 64, 69))
ONE = [(0, 74, 1), (1, 81, 3), (4, 79, 1), (5, 77, 2), (7, 79, 1)]
TWO = [(8, 81, 1), (9, 84, 3), (12, 82, 1), (13, 81, 1), (14, 79, 2)]
def up(tune, by, at=0): return [(b+at, m+by, l) for b, m, l in tune]

# ---------------------------------------- 0-14: already moving. The pulse, then the melody hinted low, then the charge
def part0():
    big(0, 1.); blow(0, 26, 2.6, .9)
    pulse(0, 2, *D, .55, .7); pulse(4, 1, *Bb, .7, .8, .5); pulse(6, 1, *F, .8, .9, .7); pulse(8, 1, *D, .95, 1., .9, True); pulse(10, 1, *Bb, 1., 1.1, 1., True); pulse(12, .5, *C, 1.1, 1.2, 1., True)
    pad(0, 4, *D, .5, 1.5); pad(4, 2, *Bb, .6); pad(6, 2, *F, .7); pad(8, 2, *D, .8, .1, .6, 6000, .3); pad(10, 2, *Bb, .9, .1, .6, 6000, .45); pad(12, 1, *C, 1., .1, .2, 6500, .6)
    groove(2, 3, .5, 'walk', .75); groove(8, 2, .75, 'half', .9); fill(12, 13, .85)
    sing(up(ONE, -12), 2, .6, .8, 0, .5, a=.1); sing(up(TWO[:2], -12), 6, .7, .8, 0, .6, a=.08)      # 2 and 6: the horns, far
    sing(ONE, 8, .8, .8, .5, .7); sing([(0, 82, 1), (1, 84, 1)], 12, .95, .9, .6, .8, .4)
    for t, g in ((2, .5), (4, .6), (6.5, .5), (8, .8), (10, .8), (11.5, .6)): big(t, g, 1.8)
    swell(11, 13, (62, 67, 72, 76), .9); put('efeito', blade(), 6.62, .8)
    big(13, 1.15, 4); crash(13, .9); blow(13, 26, 3., 1.)

# ---------------------------------------- 13-20: the blow rings on, the pulse goes on under the names, a bell remembers the melody
def part1():
    for t, b, (r, c), g in ((13, .5, D, .7), (14, 1, D, .8), (16, 1, Bb, .85), (18, 1, C, .95)): pulse(t, b, r, c, g, g+.05)
    pad(13, 3, *D, .55, .05, 1.2, 4000, .35); pad(16, 2, *Bb, .5, .3, .9, 4000, .25); pad(18, 2, *C, .6, .3, .5, 4500, .35)
    for b, m in ((0, 74), (1, 81), (4, 79), (5, 77), (7, 79), (8, 81), (9, 84)): put('sino', bell(m, 4), CARD+b*B, .75)
    sing([(0, 74, 1), (1, 81, 3), (4, 79, 1), (5, 77, 2), (7, 79, 1), (8, 76, 2), (10, 79, 2)], CARD, .35, .8, .5, 0, a=.2)
    big(CARD, .4); big(NAME, .7, 3); groove(18, 1, .4, 'walk'); swell(18.5, VALE, (60, 64, 67, 72), .55)

# ---------------------------------------- 20-32: the world. The melody sung whole for the first time; a drum more with every bar
def part2():
    VALLEY = (D, Bb, F, C, Bb, C)
    for i, (r, c) in enumerate(VALLEY):
        t = VALE+2*i; pulse(t, 1, r, c, 1.0+.04*i, 1.04+.04*i, .15*max(0, i-1), i > 0); pad(t, 2, r, c, .75+.07*i, .15, .8, 5500, .25+.10*i); big(t, .45+.07*i, 2)
    groove(24, 2, .5, 'walk', .6); groove(28, 2, .6, 'half', .85)
    sing(ONE, VALE, .8, 1., .6); sing(TWO, VALE, .9, 1., .7, .45); sing([(0, 82, 1), (1, 86, 3), (4, 84, 1), (5, 88, 3)], 28, 1., 1., .7, .75, .35)
    swell(30, MOON, (64, 67, 72, 76), .9); fill(31, MOON, .7); crash(VALE, .4)

# ---------------------------------------- 32-41: the same pulse, gone underground. Each phrase of words falls on a downbeat
def part3():
    big(MOON, 1., 3); blow(MOON, 26, 2.4, .9); crash(MOON, .6)
    pulse(32, 1.25, *D, 1., 1., .8); pulse(34.5, .75, *Bb, 1., 1., .8); pulse(36, 1, *Gm, .8, 1., .8); pulse(38, 1.25, *D, 1., 1.15, 1., True)
    big(34.5, .9, 3); blow(34.5, 34, 1.8, .8); pad(32, 2.5, *D, .6, .05, .4, 3500, .4); pad(34.5, 1.5, *Bb, .65, .05, .4, 3500, .45); pad(36, 2, *Gm, .8, .1, .3, 5000, .6)
    groove(33, .75, .5, 'walk'); groove(36, 1, .55, 'walk', .8); sing([(0, 74, 1), (1, 81, 2)], 33, .5, .8, .6, .4, a=.1); sing([(0, 79, 1), (1, 82, 3)], 36, .7, .9, .6, .6)
    swell(36.5, ROAR, (62, 67, 70, 74), .8); big(ROAR, 1.1, 3); blow(ROAR, 26, 2.6, 1.1); crash(ROAR, .7)
    pad(38, 2.6, 26, (62, 69, 74), .9, .05, .1, 6500, .8); groove(38, 1, .7, 'half', .9); fill(40, 40.75, 1.); swell(38.5, 40.86, (61, 64, 69, 73, 76), 1.1)

# ---------------------------------------- 41-57: the hunt. The whole melody; at 49 everything steps up a tone
def part4():
    for i, (r, c) in enumerate((D, Bb, F, C, Em, C2, G2, B2)):
        t = ACT+2*i; hot = i > 3
        if i == 3: pulse(t, .5, *C, 1., 1., 1., True); pulse(t+1, .5, *B2, 1.05, 1.1, 1., True); pad(t, 1, *C, .95, .04, .3, 6500, .6); pad(t+1, 1, *B2, 1., .04, .3, 7000, .75)
        else: pulse(t, 1, r, c, .95+.03*i, None, 1., True); pad(t, 2, r, c, .9+.05*i, .04, .5, 6500, (.45 if not hot else .9)+.05*i)
        big(t, .75+.05*i, 1.8)
        if i in (0, 4): crash(t, .9+.2*hot); blow(t, 26 if not hot else 28, 2.4, .9)
    groove(41, 3.5, .85, 'half', .95); fill(48, 49, 1.); groove(49, 3, 1., 'drive', 1.1); groove(55, .5, 1.1, 'drive'); fill(56, 57, 1.15); swell(47, 49, (59, 63, 66, 71, 75), .9)
    sing(ONE, ACT, .9, 1., .8, .85); sing(TWO[:4], ACT, .95, 1., .8, .9); sing([(14, 78, 2)], ACT, 1., 1., .8, 1.)
    HOT = [(0, 76, 1), (1, 83, 3), (4, 81, 1), (5, 79, 2), (7, 81, 1), (8, 83, 1), (9, 86, 2), (11, 86, 1), (12, 87, 2), (14, 90, 2)]
    sing(HOT, 49, 1.02, 1., .9, 1., .75, .25)
    for a, l, *_ in CUTS:
        if ACT < a < HUSH and a*2 % 4 != 2: put('tambor', one(BIG), a, .35)
    swell(55, 57, (59, 63, 66, 71, 78), 1.1); big(56.08, .8, 1.5)

# ---------------------------------------- 57-61: the ground goes. The blow rings, one voice has the melody, the heart goes on
def part5():
    big(HUSH, 1., 4); blow(HUSH, 28, 2.6, .7); put('sino', bell(64, 6), HUSH, .7)
    for m, g in ((52, .5), (59, .4), (83, .28)): put('cordas', bowed(m, 3.8, VIOLIN, 5, .3, .2, .15, 4500, .05), HUSH, g)
    for b, m, l in ((1, 76, 1), (2, 83, 2.6), (4.6, 81, .6), (5.2, 79, 1.6)): put('coro', bowed(m, l*B, VOICE, 2, .10, .5, .45, 6000, .02), HUSH+b*B, .75)
    for b in (2, 2.4, 4, 4.4, 5, 5.4, 6, 6.4): put('tambor', one(BIG), HUSH+b*B, .28+.03*b)
    pulse(59, .875, *B2, .3, 1.); swell(58.6, 60.86, (59, 63, 66, 71, 75, 78), 1.25); fill(60, 60.75, .9)

# ---------------------------------------- 61-69: the height of it. Everyone, the melody in three octaves, and a road that climbs home: C, D, E
def part6():
    for t, b, (r, c), g in ((61, 1, Em, 1.15), (63, 1, C2, 1.18), (65, 1, G2, 1.2), (67, .5, C2, 1.25), (68, .5, D2, 1.3)):
        pulse(t, b, r, c, g, None, 1.1, True); pad(t, b*2, r, c, 1.35, .03, .5, 8000, 1.5); big(t, 1.15, 2)
        for m in c: put('metais', horn(m-12, b*2*.95, .95, 3, .04), t, .45)
        crash(t, .9 if b == 1 else .7)
    blow(61, 28, 3., 1.2); groove(61, 3.5, 1.2, 'glory', 1.3); fill(68, 69, 1.25)
    GLORY = [(0, 76, 1), (1, 83, 3), (4, 84, 1), (5, 88, 2), (7, 86, 1), (8, 83, 1), (9, 86, 2), (11, 83, 1), (12, 84, 1), (13, 88, 1), (14, 86, 1), (15, 90, 1)]
    sing(GLORY, LAST, 1.15, 1., 1., 1.2, 1.2, .55); swell(67, LOGO, (62, 66, 69, 74, 78), 1.)

# ---------------------------------------- 69-75.5: the name. E major, the call answered at last, and it rings
def part7():
    big(LOGO, 1.5, 5.5); crash(LOGO, 1.4, 5); blow(LOGO, 28, 4.6, 1.2)
    pad(69, 2, *E, 1.5, .03, .4, 8000, 1.7); pad(71, 1, *A2, 1.4, .05, .4, 8000, 1.6); pad(72, 2.2, *E, 1.4, .05, 1.6, 7500, 1.6)
    pulse(69, 1.5, *E, 1.1, .8, .8, True); pulse(72, 1, *E, .7, .25); groove(69, 1, 1., 'half', .9); big(71, .9, 3); big(72, 1.1, 4); crash(72, .8, 4)
    sing([(0, 88, 2), (2, 83, 1), (3, 87, 1), (4, 85, 1), (5, 81, 1), (6, 80, 1.5), (7.5, 83, .5), (8, 88, 3)], LOGO, 1.1, 1., .9, 1.15, 1.1, .3)
    for b, m in ((0, 76), (6, 80), (8, 83), (9, 88)): put('sino', bell(m, 6), LOGO+b*B, .9)

# ---------------------------------------- 75.5: one more
def part8():
    for s in range(4): put('ferro', tick(2600 if s % 2 else 3100), STING+s*B/4, 2.5)
    big(75.92, 1.2, 1.2); blow(75.92, 27, 1.2, 1.4); crash(75.92, .8, 1.2)
    for m in (61, 62, 67, 68, 73): put('coro', bowed(m, 1., VOICE, 5, .02, .2, .2, 6500, .02), 75.92, .7)

def play(k):
    """One part alone, so that they can all be played at the same time: the strips it wrote on, and where."""
    rng.bit_generator.state = np.random.default_rng(100+k).bit_generator.state; globals()[f'part{k}'](); r = {}
    for name, x in bus.items():
        on = np.flatnonzero(x.any(1))
        if len(on): r[name] = on[0], x[on[0]:on[-1]+1].astype('f4')
        bus[name] = np.zeros((N, 2))
    return r
# ---------------------------------------- the desk: each voice at its level, one hall, and the long climb of the whole
def desk():
    global bus
    with ProcessPoolExecutor(6) as pool:
        for r in pool.map(play, range(9), chunksize=1):
            for k, (i, x) in r.items(): bus[k][i:i+len(x)] += x
    def ear(x): y = band(x, 110, None, 1); return y+.35*band(y, 1800, 6000, 1)      # roughly what the ear weighs
    for k, f in {'cordas': 60, 'coro': 110, 'violino': 150, 'arco': 150, 'sino': 140, 'ferro': 1200, 'ar': 160, 'efeito': 140, 'motor': 60, 'caixa': 130}.items(): bus[k] = band(bus[k], f)
    def loud(x, hop=2400):
        p = (ear(x)**2).mean(1); p = p[:len(p)//hop*hop].reshape(-1, hop).mean(1); return 10*np.log10(p[p > p.max()*1e-3].mean()+1e-12)
    for k, (level, _) in STEMS.items(): bus[k] *= 10**((level-loud(bus[k]))/20)
    blowing = np.convolve(abs(bus['tambor']+bus['grave']+bus['caixa']).mean(1), np.ones(480)/480, 'same'); blowing = np.maximum.reduce([np.roll(blowing, s) for s in (0, 1200, 2400, 4200)])
    room = 1/(1+1.6*np.clip(np.convolve(blowing, np.ones(2400)/2400, 'same'), 0, .5))
    for k in ('cordas', 'coro', 'metais', 'arco', 'motor', 'braam'): bus[k] *= room[:, None]
    bus['violino'] *= (room**.45)[:, None]
    size = 2**int(np.ceil(np.log2(N+3*R))); n = int(3*R); t = np.arange(n)/R; dry = sum(bus.values()); wet = sum(bus[k]*s for k, (_, s) in STEMS.items()); hall = np.zeros((N, 2))
    for ch in (0, 1):
        ir = band(rng.normal(size=n), 200, 7000)*np.exp(-t*3.2)*.5+band(rng.normal(size=n), 180, 2400)*np.exp(-t*2.1)*.6; ir *= np.clip((t-.022)/.03, 0, 1)
        for _ in range(9): j = int(rng.uniform(.009, .07)*R); ir[j] += rng.choice((-1, 1))*rng.uniform(1.5, 4)*np.exp(-j/R*18)
        ir /= np.sqrt((ir**2).sum()); hall[:, ch] = np.fft.irfft(np.fft.rfft(wet[:, ch], size)*np.fft.rfft(ir, size), size)[:N]
    mix = band(dry+hall, 28); low = band(mix, None, 140); high = mix-low; low = np.repeat(low.mean(1)[:, None], 2, 1); mix = low+high; at = np.arange(N)/R
    # The climb, in dB: this is what makes the height feel high.  Then the ear's own levels are leaned towards it, slowly, so no bar breaks the line.
    LINE = ((0, -21), (4, -20), (8, -17), (12.9, -14), (13, -12), (14.5, -25), (18, -25), (20, -21.5), (26, -20), (31.8, -16.5), (32, -15), (33, -21.5), (36, -20.5), (37.9, -16), (38, -14), (40.7, -15), (41, -17), (48.9, -16), (49, -14.8),
            (56.9, -13.6), (57.4, -19), (58.3, -27), (59, -26), (60.8, -14), (61, -9.2), (69, -8.8), (71, -9.6), (74.2, -17), (75.45, -34), (75.9, -32), (75.93, -11), (78, -24))
    want = np.interp(at, *zip(*LINE)); hop = 480
    p = (ear(mix)**2).mean(1); q = np.convolve(p[:N//hop*hop].reshape(-1, hop).mean(1), np.hanning(121)/np.hanning(121).sum(), 'same')      # over a little more than a bar
    have = np.interp(at, (np.arange(len(q))+.5)*hop/R, 10*np.log10(q+1e-7)); gain = np.clip(want-have, -14, 9); k = np.hanning(9601); size = 2**int(np.ceil(np.log2(N+9601)))
    smooth = np.fft.irfft(np.fft.rfft(gain, size)*np.fft.rfft(k/k.sum(), size), size)[4800:4800+N]
    for x in (13., 41., 61., 69., 75.92):       # a downbeat takes its new level at once
        i, j = int((x-.012)*R), int((x+.2)*R); w = int(.11*R); smooth[i-w:i] = np.linspace(smooth[i-w], gain[i-w], w); smooth[i:j] = np.linspace(gain[j], smooth[j], j-i)
    mix *= 10**(smooth/20)[:, None]
    # Only two breaths in the whole piece, each before a door opens.
    hold = np.interp(at, [40.80, 40.88, 40.995, 41, 60.78, 60.87, 60.995, 61, 77, 77.9], [1, .07, .05, 1, 1, .05, .03, 1, 1, 0])
    def soften(x, top=.94):        # a look ahead limiter: the peaks bow, nothing is crushed
        pk = np.maximum.reduceat(abs(x).max(1), np.arange(0, len(x), 48)); w = 5; pk = np.max([np.roll(pk, s) for s in range(-w, w+1)], 0); g = np.minimum(1, top/np.maximum(pk, 1e-6)); rel = g.copy()
        for i in range(1, len(rel)): rel[i] = min(g[i], rel[i-1]+(1-rel[i-1])*.012)
        rel = np.convolve(np.pad(rel, 2, 'edge'), np.ones(5)/5, 'valid'); return x*np.interp(np.arange(len(x)), np.arange(len(rel))*48+24, rel)[:, None]
    mix = soften(mix*hold[:, None]*1.12)*env(N, .002, .05)[:, None]; mix *= .94/abs(mix).max(); assert np.isfinite(mix).all()
    def save(p, x):
        with wave.open(str(p), 'wb') as f: f.setparams((2, 2, R, 0, 'NONE', '')); f.writeframes((np.clip(x, -1, 1)*32767).astype('<i2').tobytes())
    save(sys.argv[1], mix)
    if len(sys.argv) > 2:
        Path(sys.argv[2]).mkdir(parents=True, exist_ok=True)
        for k, x in bus.items(): save(Path(sys.argv[2], k+'.wav'), x*.5)
    PARTS = ((0, 8, 'abertura'), (8, 13, 'carga'), (13, 20, 'cartelas'), (20, 26, 'vale 1'), (26, 32, 'vale 2'), (32, 38, 'palavras'), (38, 40.7, 'urro'), (41, 49, 'caça 1'), (49, 57, 'caça 2'), (57, 60, 'silêncio'), (61, 69, 'clímax'), (69, 74, 'nome'), (75.9, 77, 'ferrão'))
    db = lambda x: 10*np.log10((x**2).mean()+1e-9); eb = {k: ear(x) for k, x in bus.items()}
    print(' '*9, '  mix', ' '.join(f'{k[:6]:>6}' for k in bus))
    for a, b, nome in PARTS: s = slice(int(a*R), int(b*R)); print(f'{nome:9}{db(mix[s]):6.1f}', ' '.join(f'{db(x[s]):6.0f}' for x in eb.values()))

if __name__ == '__main__': desk()

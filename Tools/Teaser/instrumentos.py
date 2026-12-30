"""Os instrumentos da trilha: cada som é calculado aqui, sem amostras nem arquivos de terceiros."""
import numpy as np
from corte import END
R = 48000
N = int(R*(END+.4))
rng = np.random.default_rng(11)
bus = {}

def hz(m): return 440*2**((m-69)/12)
def put(stem, x, t, gain=1., pan=0.):
    i = int(t*R)
    if i < 0: x, i = x[-i:], 0
    x = x[:max(0, N-i)]
    if x.ndim == 1: a = (pan+1)*np.pi/4; x = np.stack([x*np.cos(a), x*np.sin(a)], 1)
    bus[stem][i:i+len(x)] += x*gain
def band(x, lo=None, hi=None, order=2):
    n = len(x); m = 1
    while m < n: m *= 2
    f = np.fft.rfftfreq(m, 1/R); f[0] = 1e-3; g = np.ones_like(f)
    if lo: g /= np.sqrt(1+(lo/f)**(2*order))
    if hi: g /= np.sqrt(1+(f/hi)**(2*order))
    if x.ndim == 2: return np.stack([band(x[:, c], lo, hi, order) for c in (0, 1)], 1)
    return np.fft.irfft(np.fft.rfft(x, m)*g, m)[:n]
def env(n, a, r):
    e = np.ones(n); a = min(int(a*R), n); r = min(int(r*R), n)
    if a: e[:a] *= np.sin(np.linspace(0, np.pi/2, a))**2
    if r: e[-r:] *= np.cos(np.linspace(0, np.pi/2, r))**2
    return e
def drift(n, rate, depth):
    """A slow wandering, as of a hand or a breath."""
    k = max(4, int(n/R*rate)+4); return np.interp(np.arange(n), np.linspace(0, n, k), rng.normal(0, depth, k))

def table(f, shape, bright):
    """One turn of a wave, from the strength of each partial at its own frequency."""
    K = int(min(15000, bright)/f)+1; k = np.arange(1, max(2, K)+1); spec = np.zeros(1025, complex)
    k = k[k < 1000]; spec[k] = shape(f*k, k)*np.exp(1j*np.random.default_rng(3).uniform(0, 6.28, len(k)))
    w = np.fft.irfft(spec, 2048)*1024; return np.append(w, w[0])
def read(w, ph):
    p = (ph % 1)*2048; i = p.astype(int); q = p-i; return w[i]*(1-q)+w[i+1]*q
def peaks(f, *ps): return sum(a*np.exp(-((f-c)/w)**2) for c, w, a in ps)

VIOLIN = lambda f, k: (1/k)*(.35+peaks(f, (290, 60, .9), (470, 90, .9), (700, 160, .5), (1100, 300, .4), (2500, 900, .9)))/(1+(f/5200)**3)
RAW = lambda f, k: (1/k**.8)*(.3+peaks(f, (420, 90, .8), (820, 160, .9), (1500, 350, .7), (3000, 800, 1.1)))/(1+(f/6500)**3)
VOICE = lambda f, k: (1/k**.7)*(.01+peaks(f, (580, 110, 1.), (980, 140, .5), (2600, 260, .13), (3300, 300, .08)))
MALE = lambda f, k: (1/k**.6)*(.012+peaks(f, (430, 90, 1.), (780, 110, .45), (2400, 250, .10), (2900, 260, .07)))

def bowed(m, d, shape=VIOLIN, players=6, a=.09, r=.25, vib=.35, bright=11000, noise=.05, slide=0., spread=.8, accent=0.):
    """Players of one line: each with a pitch, a vibrato, a start and a place of their own."""
    n = int((d+r)*R); t = np.arange(n)/R; out = np.zeros((n, 2)); w = table(hz(m), shape, bright)
    for p in range(players):
        late = rng.uniform(0, .018) if players > 1 else 0
        cents = rng.normal(0, 5 if players > 1 else 1)+drift(n, 3, 2.5)-slide*100*np.exp(-t*16)+vib*30*np.sin(2*np.pi*np.cumsum(rng.uniform(5.1, 6.1)+drift(n, 2, .3))/R+rng.uniform(0, 6.28))*np.clip((t-.16)/.35, 0, 1)
        y = read(w, np.cumsum(hz(m)*2**(cents/1200))/R+rng.uniform())*(1+drift(n, 7, .06))
        if noise: y += band(rng.normal(size=n), 1800, 7000)*noise*(1+4*np.exp(-t*30))*abs(w).max()*.5
        e = np.interp(t-late, [-1, 0, a, d, d+r*.45, d+r], [0, 0, 1, .9, .3, 0]); e = e*(1+accent*np.exp(-t*7))
        g = ((p/(max(1, players-1))*2-1)*spread+1)*np.pi/4 if players > 1 else np.pi/4
        out[:, 0] += y*e*np.cos(g); out[:, 1] += y*e*np.sin(g)
    return out/np.sqrt(players)/12


def string(m, d, pos=.13, soft=.35, keep=.997, metal=.5):
    """One string: a pluck that runs round and round, losing a little of its edge at every turn."""
    f = hz(m); P = int(2*R/f); turns = int(d*f)+2
    b = band(np.tile(rng.uniform(-1, 1, P), 3), None, 1500+9500*metal)[P:2*P]
    b = b-np.roll(b, max(1, int(pos*P))); b -= b.mean(); o = np.empty((turns, P)); g = keep**(196/f if f > 196 else 1); last = b[-1]
    for k in range(turns):
        o[k] = b; prev = np.concatenate([[last], b[:-1]]); last = b[-1]; b = g*((1-soft)*b+soft*prev)
    y = o.ravel(); q = np.arange(int(d*R))*(f*(P+soft)/R); return np.interp(q, np.arange(len(y)), y)

def skin(f, d, stick, drop, tight=1.):
    n = int(d*R); t = np.arange(n)/R; y = np.zeros(n); f = f*rng.normal(1, .008)
    for q, a, k in ((1, 1, 3.6), (1.593, .5, 8), (2.136, .3, 11), (2.295, .22, 13), (2.653, .16, 16), (2.917, .12, 19), (3.6, .08, 25)):
        y += a*rng.uniform(.8, 1.1)*np.sin(2*np.pi*np.cumsum(f*q*(1+drop*np.exp(-t*42)))/R+rng.uniform(0, .5))*np.exp(-t*k*tight)
    y += stick*(band(rng.normal(size=n), 700, 5200)*np.exp(-t*130)*1.7+band(rng.normal(size=n), 160, 800)*np.exp(-t*38)*1.1)
    return np.tanh(y*1.25)*env(n, .0006, .12)
def crowd(f, d=1.4, stick=.4, drop=.5, men=5, tight=1.):
    """Several drums on one stroke, never quite together."""
    out = np.zeros((int((d+.04)*R), 2))
    for p in range(men):
        y = skin(f*(1+.035*(p-men/2)), d, stick, drop, tight); i = int(abs(rng.normal(0, .006))*R); g = ((p/max(1, men-1)*2-1)*.55+1)*np.pi/4
        out[i:i+len(y), 0] += y*np.cos(g); out[i:i+len(y), 1] += y*np.sin(g)
    return out/men**.6
BIG = [crowd(61.7, 1.7, .35, .7, 6) for _ in range(5)]; MID = [crowd(82.4, .9, .55, .45, 5, 1.4) for _ in range(5)]; TOP = [crowd(142, .4, .9, .25, 3, 2.2) for _ in range(5)]
def one(kit): return kit[rng.integers(len(kit))]

def ganza(d=.10):
    n = int(d*R); t = np.arange(n)/R; return band(rng.normal(size=n), 5200, 12500)*(np.sin(np.pi*np.minimum(t/d, 1))**1.6)*(1+.6*np.sin(2*np.pi*95*t))
def bell(m, d=6.):
    n = int(d*R); t = np.arange(n)/R; y = np.zeros((n, 2))
    for q, a, k in ((.5, .6, .45), (1, 1, .7), (1.183, .7, 1.), (1.506, .4, 1.4), (2, .8, 1.6), (2.51, .35, 2.6), (2.66, .3, 2.8), (3.01, .25, 3.6), (4.17, .2, 5), (5.43, .14, 7.5), (6.8, .1, 11)):
        for c in (0, 1): y[:, c] += a*np.sin(2*np.pi*hz(m)*q*(1+(c-.5)*.0011)*t+rng.uniform(0, 6))*np.exp(-t*k)
    y += (band(rng.normal(size=n), 2500, 9000)*np.exp(-t*120))[:, None]*.6
    return y*env(n, .0008, 1.)[:, None]*.2

def boom(d=3.6, f=38):
    n = int(d*R); t = np.arange(n)/R; y = np.sin(2*np.pi*np.cumsum(f*(1+2.2*np.exp(-t*20)))/R)*np.exp(-t*1.35)+band(rng.normal(size=n), 35, 500)*np.exp(-t*7)*1.8
    return np.tanh(y*1.6)*env(n, .001, .6)
def horn(m, d, blow=1., players=3, a=.06):
    """Low brass: the harder the breath, the more edge; it opens as it is blown."""
    r = .3; n = int((d+r)*R); t = np.arange(n)/R; out = np.zeros((n, 2)); f = hz(m)
    ws = [table(f, lambda q, k, c=c: 1/k**.35*np.exp(-(q/c)**1.1)*(1+peaks(q, (520, 200, .8))), 9000) for c in (320, 900, 2100)]
    push = np.clip(np.interp(t, [0, a, a+.12, d*.6+.2, d+.21, d+.3], [0, 1, .78, .72, .5, 0])*blow, 0, 1.2)*(1+drift(n, 8, .03))
    for p in range(players):
        ph = np.cumsum(f*2**((rng.normal(0, 4)+drift(n, 3, 3)-60*np.exp(-t*32))/1200))/R+rng.uniform(); u = push*2; y = read(ws[0], ph)*np.clip(1-u, 0, 1)+read(ws[1], ph)*np.clip(1-abs(u-1), 0, 1)+read(ws[2], ph)*np.clip(u-1, 0, 1)
        g = ((p/max(1, players-1)*2-1)*.5+1)*np.pi/4; out[:, 0] += y*push*np.cos(g); out[:, 1] += y*push*np.sin(g)
    return out*env(n, .008, .2)[:, None]/players**.5/14
def rise(d, top=7500):
    n = int(d*R); u = np.linspace(0, 1, n); y = np.zeros((n, 2))
    for i in range(12):
        c = i/11; w = np.clip(1-abs(u-c)*7, 0, 1); lo = 160*(top/160)**c; y += band(rng.normal(size=(n, 2)), lo*.8, lo*1.5)*w[:, None]
    return y*(u**2.4)[:, None]*env(n, 0, .012)[:, None]

def saw(m, d, bright, voices=5, wide=9, sag=0.):
    """Many saws a hair apart: the engine under the brass."""
    n = int(d*R); w = table(hz(m), lambda f, k: 1/k*np.exp(-(f/bright)**2), 14000); out = np.zeros((n, 2)); t = np.linspace(0, 1, n)
    for v in range(voices):
        y = read(w, np.cumsum(hz(m)*2**((rng.normal(0, wide)-sag*100*t**2)/1200))/R+rng.uniform()); g = ((v/(voices-1)*2-1)*.8+1)*np.pi/4
        out[:, 0] += y*np.cos(g); out[:, 1] += y*np.sin(g)
    return out/voices**.5/200
def braam(m, d, bend=.6):
    """The trailer's horn: brass and saws driven hard, opening with the blow and sinking as they die."""
    n = int(d*R); u = np.arange(n)/R; dark = sum(saw(m+q, d, 380, 5, 8, bend) for q in (0, 7, 12)); lit = sum(saw(m+q, d, 2600, 5, 11, bend) for q in (0, 12, 19))
    y = dark*1.2+lit*(np.exp(-u*1.9)*(1-np.exp(-u*22)))[:, None]*1.3; y += .5*lit*(np.exp(-((u-.10)/.09)**2))[:, None]
    y = np.tanh(y/abs(y).max()*3.4); return y*(np.interp(u, [0, .03, d*.35, d], [0, 1, .7, 0])**1.2)[:, None]
CHUG = {}
def chug(m, d=.11, open_=False):
    """A driven low string struck and stopped: the motor of the action."""
    key = m, d, open_
    if key not in CHUG:
        n = int((d+.03)*R); u = np.arange(n)/R; y = sum(saw(m+q, d+.03, 3200 if open_ else 1500, 3, 5)*g for q, g in ((0, 1), (7, .8), (12, .6))); y = y/abs(y).max()*np.exp(-u*(3 if open_ else 11))[:, None]
        y = band(np.tanh(y*7), 70, 4200, 2)+band(rng.normal(size=(n, 2)), 1200, 5000)*np.exp(-u*190)[:, None]*.5; CHUG[key] = y*env(n, .001, .03)[:, None]
    return CHUG[key]
def snare(d=.9):
    n = int(d*R); u = np.arange(n)/R; y = band(rng.normal(size=(n, 2)), 260, 8500)*(np.exp(-u*17)+.25*np.exp(-u*5))[:, None]+(np.sin(2*np.pi*np.cumsum(178*(1+.6*np.exp(-u*60)))/R)*np.exp(-u*19))[:, None]*.9
    return np.tanh(y*1.7)*env(n, .0005, .2)[:, None]
def tick(f=3100):
    n = int(.05*R); u = np.arange(n)/R; return (np.sin(2*np.pi*f*u)+.6*np.sin(2*np.pi*f*1.47*u))*np.exp(-u*150)+band(rng.normal(size=n), 3000, 9000)*np.exp(-u*260)
def siren(d, m0, m1):
    """A chord dragged upwards, trembling faster and faster."""
    n = int(d*R); u = np.linspace(0, 1, n); y = np.zeros((n, 2))
    for q in (0, .12, 7, 12): 
        w = table(hz(m1+q), lambda f, k: 1/k, 7000); y[:, 0] += read(w, np.cumsum(hz(m0+q+(m1-m0)*u**1.6))/R); y[:, 1] += read(w, np.cumsum(hz(m0+q+.07+(m1-m0)*u**1.6))/R)
    shake = .55+.45*np.sin(2*np.pi*np.cumsum(4+14*u**2)/R); return y/600*(u**2.2*shake)[:, None]*env(n, 0, .01)[:, None]
def whoosh(d=.7, at=.6, lo=250, hi=5200):
    """Air parted by something fast, from one side to the other."""
    n = int(d*R); u = np.arange(n)/n; y = np.zeros(n); x = rng.normal(size=n)
    for i in range(8): c = i/7; f = lo*(hi/lo)**c; y += band(x, f*.7, f*1.5)*np.exp(-((u-at*(.45+.55*c))/.16)**2)
    p = (np.clip(u*1.1, 0, 1)*1.4+.1)*np.pi/3.2; return np.stack([y*np.cos(p), y*np.sin(p)], 1)*env(n, .02, .08)[:, None]
def blade(d=1.6, f=1870):
    """Steel leaving the scabbard and ringing."""
    n = int(d*R); u = np.arange(n)/R; y = sum(a*np.sin(2*np.pi*f*q*u+q)*np.exp(-u*k) for q, a, k in ((1, 1, 4), (1.506, .7, 5), (2.23, .6, 7), (3.11, .5, 9), (4.27, .35, 13)))*np.clip((u-.10)/.05, 0, 1)
    s = band(rng.normal(size=n), 3000, 12000)*np.exp(-((u-.09)/.055)**2)*1.6; return (y*.5+s)*env(n, .001, .3)

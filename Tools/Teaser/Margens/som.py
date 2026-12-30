"""Som de Margens de Tekoa. A orquestra é a faixa original do Sound, em estéreo.
Os bichos e o vale vêm da gravação do jogo. Vento, passagens e impactos seguem a montagem."""
import wave
import numpy as np
from montar import END, FPS, ROOT, WORK

R = 48000
N = R*END//FPS
rng = np.random.default_rng(287)
fx = np.zeros((N,2))


def read(file):
    with wave.open(str(file),'rb') as f:
        assert f.getsampwidth()==2 and f.getframerate()==R
        return np.frombuffer(f.readframes(f.getnframes()),'<i2').reshape(-1,f.getnchannels())[:,:2]/32768.


def lay(x,at,peak,pan=0.,fade_in=.006,fade_out=.04):
    if x.ndim==1:
        angle = np.pi*(1+pan)/4
        x = x[:,None]*np.stack((np.cos(angle),np.sin(angle)),axis=-1)
    start = round(at*R)
    duration = min(len(x),N-start)
    t = np.arange(duration)/R
    envelope = np.sin(np.pi/2*np.clip(np.minimum(t/fade_in,(duration/R-t)/fade_out),0,1))**2
    fx[start:start+duration] += x[:duration]*envelope[:,None]*peak/max(abs(x).max(),.0001)


def take(name,first,length,at,gain,pace=1,pan=0.,fade=.025):
    x = read(WORK/f'sons/t-{name}.wav')[round(first*R):round((first+length)*R)]
    if pace!=1:
        ix = np.arange(0,len(x),pace)
        x = np.stack([np.interp(ix,np.arange(len(x)),c) for c in x.T],axis=1)
    x *= np.array([1-pan,1+pan])
    lay(x,at,gain,fade_in=fade,fade_out=min(length*.32,fade*4))


def air(n,low,high):
    f = np.fft.rfftfreq(n,1/R)
    band = np.exp(-(f/high)**2)*(1-np.exp(-(f/low)**2))
    x = np.fft.irfft(np.fft.rfft(rng.normal(size=n))*band,n)
    return x/(x.std()+1e-8)


def sweep(hit,span,gain,pan=0.,body=330):
    n = round(R*span)
    u = np.linspace(0,1,n)
    rise = np.where(u<.69,np.exp((u-.69)*6),np.exp((.69-u)*13))
    x = (air(n,90,body)+.44*air(n,body,5*body)*rise)*rise
    lay(x,hit-span*.69,gain,pan*(2*u-1))


def impact(at,weight,metal=0):
    t = np.arange(round(.9*R))/R
    bass = np.sin(2*np.pi*(49*t+2.7*(1-np.exp(-27*t))))*np.exp(-7*t)
    click = air(len(t),160,1800)*np.exp(-70*t)
    ring = sum(np.cos(t*(np.pi*2*f))*np.exp(-t*(7+f/520)) for f in (1653,2430,3997,5297))
    lay(bass+.56*click+metal*ring,at,weight,fade_in=.0015)


def mix():
    fx.fill(0)
    music = read(ROOT/'Art/Teaser/Margens-de-Tekoa.wav')
    assert music.shape==(N,2)
    take('lago',0,4.4,.04,.029,fade=.43)
    sweep(3.97,1.42,.039,-.64,230)
    sweep(7.97,1.65,.077,.52,480)
    take('queda',.11,3.1,9.58,.069,fade=.74)
    take('lago',1.01,5.1,12.15,.028,fade=.56)
    for when,at,speed,pan in [(13.68,1.49,1.27,-.3),(13.99,1.49,1,.27),(14.37,2.52,1.17,0)]:
        take('pingo',at,.48,when,.063,speed,pan)
    take('asa',.81,1.1,16.83,.078,.94,.08)
    sweep(18,1.27,.082,-.5,196)
    take('chamado',.69,1.52,19.83,.16,.82)
    take('chamado',2.45,.69,20.83,.091,.77,-.33)
    sweep(21.99,1.31,.19,.4,410)
    impact(22,.22)
    take('chamado',2.46,.72,23.57,.135,1.18,-.24)
    sweep(24.01,.52,.20,.7)
    # A corda do arco e o assobio da flecha.
    t = np.arange(round(.22*R))/R
    twang = np.sin(2*np.pi*(152*t+.94*(1-np.exp(-t*100))))*np.exp(-t*19)
    lay(twang+.35*air(len(t),2100,9300)*np.exp(-t*65),25.68,.14,fade_in=.0005)
    sweep(25.82,.35,.151,-.85,1100)
    sweep(26.55,.67,.122,.8)
    sweep(27.96,.44,.172,.55)
    impact(28,.33,.048)
    take('asa',.84,1.19,28.69,.151,1.12,.13)
    take('asa',2.68,.47,30.56,.143,.86,-.23)
    impact(30.75,.24,.21)
    sweep(31.47,.61,.164,.52,980)
    take('runas',.56,1.25,31.41,.097,1.37)
    sweep(32.94,.44,.172,-.5)
    impact(33,.235,.155)
    sweep(33.81,.26,.183,.6,2400)
    sweep(34.95,.59,.194,-.68)
    impact(35.16,.34)
    t = np.arange(round(R*1.48))/R
    lay((air(len(t),70,475)+.31*air(len(t),2200,6800))*np.exp(-2.7*t),35.15,.242,fade_in=.021)
    take('asa',.86,1.13,36.12,.070,.88,-.22)
    sweep(38.11,1.56,.105,.64,690)
    take('lago',.1,5.53,39.67,.025,fade=.55)
    sweep(42.06,1.79,.142,-.25,470)
    impact(42.08,.254,.082)
    # O eco do vale se ouve sobretudo no grito, antes da entrada da orquestra.
    out = fx.copy()
    for delay,gain in ((.051,.107),(.086,.088),(.163,.067),(.244,.042),(.313,.034)):
        n = round(delay*R)
        out[n:] += gain*fx[:-n,::-1]
    level = np.interp(np.arange(N)/R,[0,3.8,8,16,18,21.55,22,35,36,42,45.8,47.99],
                      [1.25,1.52,1.28,1.29,1.22,1.15,1.08,1.06,1.15,1.09,1.14,1])
    bus = music*level[:,None]+out
    bus = np.tanh(bus*1.20)
    bus *= min(1.2,.825/abs(bus).max())
    bus[-6000:] *= np.linspace(1,0,6000)[:,None]
    with wave.open(str(WORK/'mix.wav'),'wb') as file:
        file.setparams((2,2,R,0,'NONE',''))
        file.writeframes((bus*32767).round().astype('<i2').tobytes())


if __name__=='__main__':
    mix()

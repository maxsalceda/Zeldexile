"""Som de O Cerco. A orquestra é a faixa original do Sound, em estéreo.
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
    src=ROOT/'Art/Teaser/O-Cerco-Efeitos.wav' if name=='fx' else WORK/f'sons/t-{name}.wav'
    x = read(src)[round(first*R):round((first+length)*R)].copy()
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
    music=read(ROOT/'Art/Teaser/O-Cerco.wav')
    assert music.shape==(N,2)
    # Abertura. O ataque cabe nas três primeiras notas. O baque atravessa a transição para o vale.
    take('fx',.22,1.72,0,.305,1.22,fade=.017)
    take('troll',1.24,1.2,.006,.18,1.04)
    impact(.38,.23,.10)
    sweep(.753,.41,.16,.44,690)
    take('fx',11.19,2.68,1.5,.44,.8,.14)
    take('troll',3.95,1.05,1.66,.315,.96,-.1)
    sweep(1.84,.84,.24,-.82)
    impact(1.905,.44,.064)
    take('fx',15.63,.59,1.77,.18,.77)
    # Ponte Central, árvore e pouso.
    take('ecos',.12,8.12,2.5,.050,.89,-.23,.56)
    take('lago',.15,6.42,3.1,.043,.73,.22,.68)
    sweep(5.28,2.21,.079,-.67,209)
    sweep(8.53,1.88,.064,.46,520)
    sweep(11.94,1.15,.153,.67,398)
    # A caçada acompanha o ostinato. Cada bicho conserva o som dele.
    take('planta',.63,1.27,12.01,.205,1,.07)
    sweep(12.61,.46,.132,-.55,1095)
    impact(12.74,.202)
    take('pingo',1.49,.47,13.29,.12,.98,.24)
    take('pingo',2.51,.62,13.77,.203,.88,-.09)
    sweep(13.89,.35,.128,-.56)
    take('asa',.76,1.25,14.39,.179,.91,.18)
    sweep(15.06,.78,.112,.64,622)
    take('asa',2.58,.53,15.59,.184,.89,-.24)
    take('fx',15.02,.64,15.77,.167,1.25)
    impact(15.91,.23,.18)
    take('chamado',.68,1.49,16.04,.275,.84,.15)
    take('chamado',2.42,.68,16.77,.146,.97,-.25)
    sweep(17.2,.56,.178,-.71)
    impact(17.34,.29,.065)
    take('runas',.56,1.21,18.10,.193,1.21)
    sweep(18.47,.54,.18,.5,1900)
    take('ecos',.41,3.35,18.93,.042,1.19,.16,.32)
    take('enxame',.46,1.58,19.87,.105,.88,.16)
    take('enxame',1.88,.83,20.87,.089,.78,-.19)
    sweep(21.77,.6,.212,-.91,1134)
    take('enxame',3.37,1.31,21.56,.109,1.04)
    impact(21.94,.171,.09)
    # A flecha dá o sinal. Passadas irregulares, em profundidade, com a frente da horda no centro.
    take('corrida',2.42,.45,22.53,.106,.89)
    take('fx',16.23,.85,22.96,.093,1.45)
    sweep(23.31,.39,.18,.94,1520)
    take('tropa',.81,.86,23.53,.235,.79)
    take('tropa',.92,.64,23.86,.11,1.28,-.45)
    take('fx',4.09,5.99,24.07,.225,.74,fade=.35)
    take('fx',6.05,4.03,27.35,.114,.61,-.38,.25)
    impact(25.01,.371)
    sweep(26.76,.73,.1,.54)
    for i in range(5):
        t=24.6+rng.uniform(0,.5)
        pan=rng.uniform(-.9,.9)
        while t<32.9:
            amp=np.interp(t,[24.6,26.5,27.7,28.74,29.6,30.13,31.62,32.88],[.022,.04,.061,.078,.053,.032,.062,.036])
            take('corrida',2.208,.179,t,amp*rng.uniform(.56,1.22),rng.uniform(.57,1.14),pan,.013)
            t+=rng.uniform(.18,.31)
    sweep(27.68,1.16,.175,-.79,240)
    take('tropa',.85,.86,28.18,.155,.88,.21)
    impact(28.93,.278,.025)
    take('fx',15.06,.51,29.52,.139,.76)
    take('tropa',1.03,.53,29.74,.097,1.32,-.28)
    # Corda que solta, ar deslocado, metal e explosão.
    t=np.arange(round(.20*R))/R
    cord=np.sin(2*np.pi*(176*t+1.4*(1-np.exp(-t*133))))*np.exp(-t*21)
    lay(cord+.36*air(len(t),2100,9300)*np.exp(-t*68),30.94,.194,fade_in=.0005)
    sweep(31.05,.62,.183,.88,1336)
    take('corrida',1.66,1.19,31.23,.166,.91)
    sweep(32.82,.52,.219,-.94,640)
    take('fx',16.22,.94,32.81,.245,1.07)
    impact(32.98,.29,.136)
    take('runas',.55,1.21,33.53,.193,1)
    take('fx',11.18,1.89,33.85,.384,1.16)
    impact(34.13,.397)
    t=np.arange(round(2.13*R))/R
    lay((air(len(t),47,356)+.38*air(len(t),1900,6050))*np.exp(-2.55*t),34.1,.307,fade_in=.019)
    # O estrondo vira o estalo da fogueira, seguido da respiração dentro da toca.
    take('espada',5.2,.99,34.66,.074,.64,fade=.056)
    take('troll',.06,1.08,35.62,.049,.68,-.16,.12)
    take('troll',3.08,.71,36.09,.132,.72)
    take('fx',.09,3.55,37.61,.33,.97)
    take('troll',1.28,1.56,37.82,.233,.82)
    sweep(39.26,.88,.185,-.7,265)
    take('troll',3.23,1.86,38.94,.3,.87)
    take('fx',15.55,.57,39.96,.17,.72)
    impact(40.155,.34,.057)
    take('troll',7.18,1.27,41.42,.209,.94,-.08)
    sweep(41.71,.53,.212,.68,1100)
    impact(41.86,.33,.077)
    take('fx',15.035,1.92,41.75,.174,1.08)
    impact(42.76,.235,.044)
    sweep(43.45,.8,.195,-.66)
    take('troll',8.49,1.43,43.25,.15,.91)
    # A lâmina no quadro e a sequência do olho.
    impact(44.055,.28)
    take('espada',1.13,1.99,44.49,.335,.74,.11)
    sweep(45.19,1.37,.144,.43,192)
    take('espada',4.69,1.98,46.84,.365,.91)
    sweep(47.49,.56,.204,.91,290)
    take('fx',16.22,.88,47.33,.198,.82)
    impact(47.63,.398,.119)
    take('fx',11.14,1.78,48.78,.233,1.07)
    sweep(49.17,.57,.23,-.88,445)
    impact(49.26,.285,.088)
    sweep(50.20,.68,.164,.93,1195)
    take('fx',15.63,.58,50.16,.239,.98)
    impact(50.28,.344,.123)
    take('raio',3.75,4.93,50.45,.284,1.11)
    take('fx',18.82,4.05,51.77,.288,1.16,fade=.15)
    sweep(52.23,.68,.23,.86,1460)
    impact(52.23,.271)
    sweep(53.28,.95,.193,-.68,575)
    sweep(54.97,1.05,.261,.31,325)
    # A última nota decai ao fundo do lago.
    impact(55.016,.42,.106)
    take('fx',11.18,2.62,54.54,.236,.66)
    take('lago',0,4.68,55.03,.056,.89,fade=.41)
    take('espada',1.27,1.74,57.12,.043,.68,-.17,.29)
    out=fx.copy()
    for seconds,gain in ((.049,.104),(.081,.082),(.139,.057),(.211,.048),(.331,.033)):
        n=round(seconds*R)
        out[n:]+=gain*fx[:-n,::-1]
    clock=np.arange(N)/R
    level=np.interp(clock,[0,1.63,3.8,9.6,11.7,12,15.78,20,24,25,32,34,36,38,39,44,49,52,55,58],
                    [1.06,1.26,1.98,1.92,1.5,1.35,1.44,1.19,1.22,1.,1.025,1.,1.64,1.1,1.,.968,.987,.855,1.09,1.5])
    bus=music*level[:,None]+out
    bus=np.tanh(bus*1.25)
    bus*=.86*min(1.18,.825/abs(bus).max())
    bus[:70]*=np.linspace(0,1,70)[:,None]
    bus[-32000:]*=np.linspace(1,0,32000)[:,None]
    with wave.open(str(WORK/'mix.wav'),'wb') as dest:
        dest.setparams((2,2,R,0,'NONE',''))
        dest.writeframes((bus*32767).round().astype('<i2').tobytes())


if __name__=='__main__':
    mix()



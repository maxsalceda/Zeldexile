"""Montagem estéreo a partir das gravações originais do trailer e do jogo."""
import sys,wave
from pathlib import Path
import numpy as np
from montar_short import END,FPS,OUT,ROOT
from som import fx,read,take,sweep,impact,air,lay,R

N=R*END//FPS

def trilha():
    original=read(ROOT/'Art/Teaser/O-Cerco.wav')
    out=original[:N].copy()
    # Juntar os tempos fortes da mesma gravação, com uma sobreposição curta
    # antes de cada ataque para que o acento continue no primeiro quadro.
    for first,at,span in [(20,5.5,.22),(45,16.5,.10)]:
        a,b,c=round(first*R),round(at*R),round(span*R)
        blend=np.linspace(0,np.pi/2,c)[:,None]
        out[b-c:b]=out[b-c:b]*np.cos(blend)+original[a-c:a]*np.sin(blend)
        out[b:]=original[a:a+N-b]
    return out

def mix():
    score=trilha()
    fx.fill(0)
    take('fx',.34,1.65,0,.32,1.27)
    take('troll',1.24,1.65,.01,.20,1.03)
    impact(.535,.226,.09)
    sweep(.90,.49,.17,-.61,490)
    take('fx',11.26,2.35,1.68,.40,.86)
    take('troll',3.91,.92,1.79,.29,.91)
    impact(2.065,.35,.117)
    take('fx',15.57,.62,1.91,.204,.91)
    take('ecos',.63,3.18,2.43,.038,.96,fade=.29)
    take('lago',.32,2.83,2.68,.047,.91,fade=.34)
    sweep(3.07,1,.113,.44,247)
    sweep(5.49,1.16,.134,.68,526)
    take('planta',.78,.89,5.5,.189,1.13)
    impact(5.99,.17)
    take('pingo',2.57,.54,6.26,.164,1.07)
    sweep(6.56,.54,.125,-.59,920)
    take('asa',.92,.97,6.67,.174,1.05)
    take('fx',15.61,.45,7.17,.171,.91)
    impact(7.32,.205,.17)
    take('chamado',.74,1.03,7.51,.186,1.12)
    sweep(8.15,.42,.145,.74,352)
    take('enxame',.52,.95,8.18,.099,.93)
    sweep(8.63,.43,.128,-.72,1160)
    take('fx',16.24,.65,8.8,.097,1.21)
    take('tropa',.83,.86,9.48,.22,.90)
    take('tropa',.92,.66,9.78,.132,1.28,-.31)
    take('fx',4.16,5.84,10.06,.224,.93,fade=.18)
    impact(10.505,.339)
    rng=np.random.default_rng(190)
    for i in range(4):
        t=10.2+.06*i
        while t<15.72:
            take('corrida',2.21,.18,t,rng.uniform(.034,.071),rng.uniform(.68,1.12),rng.uniform(-.74,.74),.012)
            t+=rng.uniform(.19,.32)
    sweep(11.72,1.08,.156,-.71,368)
    take('tropa',.88,.71,11.92,.116,.83,.25)
    impact(12.54,.241,.018)
    sweep(13.46,.74,.161,.84,760)
    take('corrida',1.74,.94,14.24,.164,.91)
    sweep(14.03,.35,.166,-.89,1840)
    sweep(15.50,.58,.206,.6,617)
    take('fx',16.23,.84,15.33,.191,1.11)
    impact(15.56,.261,.119)
    take('runas',.69,1.13,15.80,.177,1.19)
    take('fx',11.18,1.57,15.92,.322,1.05)
    impact(16.22,.306)
    take('fx',.25,1.77,16.61,.245,1.19)
    take('troll',1.32,1.07,16.81,.221,.96)
    take('troll',3.28,1.56,17.16,.26,.91)
    impact(18.11,.36,.116)
    sweep(18.91,.56,.186,-.83,610)
    take('fx',15.035,1.19,19.02,.19,1.03)
    impact(19.38,.245,.118)
    take('espada',1.16,1.9,19.78,.291,.83)
    sweep(20.04,.89,.166,-.44,211)
    take('espada',4.71,1.96,21.21,.333,.92)
    impact(21.56,.347,.082)
    sweep(22.54,.65,.221,.84,440)
    take('fx',16.22,.85,22.46,.19,1.1)
    sweep(23.33,.52,.164,-.92,985)
    impact(23.51,.31,.111)
    take('raio',3.82,3.91,23.64,.22,1.32)
    take('fx',18.89,3.88,24.48,.234,1.47,fade=.12)
    sweep(24.96,.72,.205,.82,1650)
    impact(25,.216,.08)
    sweep(26.47,.91,.256,-.28,470)
    impact(26.50,.397,.112)
    take('fx',11.11,2.07,26.15,.209,.92)
    take('lago',.09,2.5,26.42,.038,.95,fade=.23)
    bus=fx[:N].copy()
    for delay,volume in ((.049,.108),(.083,.078),(.151,.065),(.238,.046)):
        gap=round(R*delay)
        bus[gap:]+=volume*fx[:N-gap,::-1]
    curve=np.interp(np.arange(N)/R,[0,2.4,3,5.28,5.5,9.2,10.5,15,16.35,16.5,19,23.8,25,26.47,27.21,29],
                    [1.12,1.3,1.85,1.66,1.1,1.2,1.01,1.05,.88,.98,1.03,1.,.886,1.04,1.25,1.13])
    bus=np.tanh((bus+curve[:,None]*score)*1.23)
    bus*=.82*min(1.18,.83/abs(bus).max())
    bus[:80]*=np.linspace(0,1,80)[:,None]
    bus[-20300:]*=np.linspace(1,0,20300)[:,None]
    with wave.open(str(OUT/'mix.wav'),'wb') as f:
        f.setparams((2,2,R,0,'NONE',''))
        f.writeframes((bus*32767).round().astype('<i2').tobytes())
if __name__=='__main__': mix()

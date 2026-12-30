"""Montagem estéreo em 48 kHz de Quando eu acordar, sem locução.

Executar com python Tools/Filme/Ambientes/mix.py. Lê apenas as fontes WAV
exportadas do Sound e a pauta em CSV. Mantém os originais e seus DAT intactos.
"""
from pathlib import Path
import csv
import math
import wave

import numpy as np


FILME = Path(__file__).resolve().parents[3] / "Art" / "Filme"
SOM = FILME / "som"
SR = 48000
DUR = 570


def frames(t):
    return round(t * SR)


def ler(prefixo):
    arq, = (SOM / "fontes").glob(f"{prefixo}*.wav")
    with wave.open(str(arq)) as w:
        assert (w.getnchannels(), w.getframerate(), w.getsampwidth()) == (2, SR, 2)
        return np.frombuffer(w.readframes(w.getnframes()), dtype="<i2").reshape(-1, 2).astype(np.float32) / 32768


def amp(db):
    return 10 ** (db / 20)


def nivel(v):
    return 20 * math.log10(max(v, 1e-12))


def media(x):
    return np.sqrt(np.mean(np.square(x), dtype=np.float64))


def curva(n):
    return np.sin(np.linspace(0, np.pi / 2, n, dtype=np.float32))[:, None]


def fade(x, entrada, saida):
    for amostras, segundos in ((x, entrada), (x[::-1], saida)):
        n = min(len(x), frames(segundos))
        if n:
            amostras[:n] *= curva(n)


def trecho(fonte, a, b, velocidade):
    x = fonte[frames(a):frames(b)].copy()
    x -= np.mean(x, axis=0, dtype=np.float64)
    if velocidade == 1:
        return x
    indices = np.arange(len(x), dtype=np.float64)
    novo = np.arange(0, len(x) - 1, velocidade)
    return np.column_stack([np.interp(novo, indices, y) for y in x.T]).astype(np.float32)


def posicionar(destino, t, x, db, entrada, saida, panoramica=0, limite=-7):
    pico = np.max(np.abs(x))
    assert pico > 0, f"Fonte muda em {t}"
    x *= min(amp(db) / media(x), amp(limite) / pico)
    if panoramica:
        x *= np.sqrt([1 - panoramica, 1 + panoramica])
    fade(x, entrada, saida)
    i = frames(t)
    assert 0 <= i and i + len(x) <= len(destino), (t, len(x) / SR)
    destino[i:i + len(x)] += x


def tapete(destino, trecho_base, inicio, fim, db, entrada=1, saida=1, deslocamento=0):
    """Sobrepõe as pontas da ambiência sem inverter o som da água ou dos pássaros."""
    duracao = frames(fim) - frames(inicio)
    sobre = min(frames(1.8), len(trecho_base) // 4)
    volta = len(trecho_base) - sobre
    ciclo = trecho_base[:volta].copy()
    transicao = curva(sobre)
    ciclo[:sobre] *= transicao
    ciclo[:sobre] += trecho_base[-sobre:] * transicao[::-1]
    deslocamento = frames(deslocamento) % volta
    n = math.ceil((duracao + deslocamento) / volta)
    x = np.tile(ciclo, (n, 1))[deslocamento:deslocamento + duracao]
    posicionar(destino, inicio, x, db, entrada, saida, limite=-16)


def reservar_voz(pista):
    """Atenua apenas a cama antes das falas. Efeitos pontuais seguem em outra etapa."""
    ganho = np.ones(len(pista) // 48, dtype=np.float32)
    with open(FILME / 'roteiro' / 'falas.csv', encoding='utf-8-sig', newline='') as f:
        for fala in csv.DictReader(f):
            i, j = [round(float(fala[nome]) * 1000) for nome in ('inicio', 'fim')]
            # As frases próximas conservam a mesma sensação de espaço.
            curva_db = np.interp(np.arange(i - 450, j + 940), [i - 450, i, j + 120, j + 940], [1, amp(-5.5), amp(-5.5), 1])
            v = ganho[i - 450:j + 940]
            np.minimum(v, curva_db, out=v)
    pista.reshape(-1, 48, 2)[:] *= ganho[:, None, None]


def imprimir(destino, pista):
    rms = nivel(media(pista))
    pico = nivel(np.max(np.abs(pista)))
    ataque = min(-30 - rms, -7 - pico)
    pista *= amp(ataque)
    print(f"Estéreo {len(pista) / SR:.3f} s, RMS {rms+ataque:.2f} dBFS, pico {pico+ataque:.2f} dBFS")
    with wave.open(str(destino), "wb") as arq:
        arq.setparams((2, 2, SR, 0, "NONE", "NONE"))
        for i in range(0, len(pista), SR * 10):
            trecho_pcm = np.rint(pista[i:i+SR*10] * 32767).astype('<i2')
            arq.writeframesraw(trecho_pcm.tobytes())


def montar():
    pista = np.zeros((frames(DUR), 2), dtype=np.float32)
    paisagens(pista)
    musica(pista)
    reservar_voz(pista)
    pontuais(pista)
    # A manhã sem resposta e a interrupção da badalada têm silêncio próprio.
    for i, f, corte in [(49, 52, 0.08), (296, 297.25, 0.002)]:
        pista[frames(i):frames(f)] = 0
        fade(pista[:frames(i)], 0, corte)
        fade(pista[frames(f):], .18, 0)
    fade(pista, .03, .12)
    imprimir(SOM / "ambientes.wav", pista)


def paisagens(pista):
    ar = ler('music-114s-')
    quarto = trecho(ar, .4, 18.5, 1)
    rio = trecho(ar, 20, 37.4, 1)
    mar = trecho(ar, 39, 58.5, 1)
    lenha = trecho(ar, 59.75, 75.65, 1)
    vento = trecho(ar, 76.5, 89.5, 1)
    aves = trecho(ar, 94.8, 113.7, 1)
    # Cada linha marca fonte, entrada, saída, nível, fades e ponto de escuta.
    for regiao in [
        (quarto, 0, 49, -42, .3, 1.8, 0),
        (vento, 37.5, 48.2, -46, 6, 2.2, 2),
        (quarto, 52, 153.5, -40, .2, 2, 9),
        (vento, 53.8, 69, -36, 4, 3, 0),
        (lenha, 67, 78, -39, 2, 1, 1),
        (aves, 94.1, 99.7, -38, .9, 1.3, 4),
        (aves, 140.5, 142.4, -39, .4, .65, 4),
        (vento, 150.7, 182.5, -38, 2, 3.3, 5),
        (lenha, 178.8, 198, -35, 2, 2, 9),
        (rio, 194.9, 259, -33, 3.3, 2, 1.4),
        (vento, 222, 231, -40, 2.5, 3, 4),
        (mar, 256.4, 270.6, -32, 1.1, 3.1, 0),
        (vento, 258, 296, -35, 2, .001, 1),
        (quarto, 266, 274, -39, 1.3, 1.3, 9),
        (quarto, 297.25, 325, -41, .3, 2, 2),
        (mar, 322.8, 352, -41, 3.1, 1.1, 11),
        (lenha, 324, 352, -36, 1, 2.2, 3),
        (mar, 351, 362, -33, 2.1, 1.8, 0),
        (aves, 359, 370, -38, 3, 1, 0),
        (lenha, 361, 367, -35, 1, 2, 4),
        (vento, 365, 386.8, -34, 3.5, 2, 0),
        (lenha, 382.7, 387, -40, .8, .9, 4),
        (quarto, 386.5, 408.4, -42, .8, 3, 7),
        (vento, 404.8, 411, -38, 1, 3.2, 6),
        (quarto, 405.8, 458, -40, 2, 3, 6),
        (mar, 406, 458.8, -44, 2, 2, 5),
        (vento, 453.3, 485.5, -38, 3.7, 2.6, 3),
        (mar, 456, 484, -40, 4, 3, 1),
        (aves, 480.7, 489, -36, 1.5, 2, 6),
        (lenha, 484, 489.8, -39, 2.1, 1, 1),
        (vento, 488.1, 507, -32, 3.4, 3.5, 3),
        (mar, 500.6, 519.2, -32, 5.2, 2.6, .2),
        (aves, 517.8, 570, -35, 1.5, 0, 9),
        (vento, 517, 570, -43, 2.4, 0, 8),
        (lenha, 518, 570, -36, .5, 0, 4),
    ]:
        tapete(pista, *regiao)
    for t, a, b, ganho, lado, vel in [
        (15, 22.2, 23.9, -39, -.36, 1.18),   # bacia, do outro lado do quarto
        (195.25, 30.6, 31.9, -34, .27, 1.22),
        (254.35, 24.1, 25.8, -29, .18, .85),
        (259.1, 81.1, 83, -31, -.09, 1.25),
        (357.1, 23.8, 25.2, -30, -.26, .72),
        (367.4, 80.1, 82.2, -29, -.19, 1.14),
        (379.4, 83.1, 85.9, -29, .17, .89),
        (496.8, 77, 80.4, -28, .1, .96),
        (520, 27.7, 29.5, -30, -.22, 1.34),
        (522.1, 22.1, 23.3, -30, -.19, 1.16),
        (532.1, 30, 32.4, -36, .23, 1.15),
        (534, 82.5, 85.1, -30, -.16, .93),
        (566.8, 25, 27, -39, -.3, .8),
        (567.4, 98.2, 100.5, -33, .25, .99),
    ]:
        posicionar(pista, t, trecho(ar, a, b, vel), ganho, .15, .4, lado, -17)


def musica(pista):
    partitura = ler('music-136s-')
    # Os compassos de Lira regressam quando ela reconhece o pai. O banco
    # guardado recebe a mesma frase da separação, agora com a caneca em quadro.
    for t, a, b, db, ataque, cauda in [
        (17.6, 0, 20.8, -32, .4, 1.8),
        (65.65, 21, 33, -30, .5, 2.2),
        (109.2, 21, 44.7, -32, .4, 2.2),
        (154.9, 89, 108.8, -33, .9, 2),
        (231.7, 44.9, 66.8, -30, 1.2, 1.8),
        (267, 21, 44.8, -29, .3, 2.1),
        (303.1, 0, 20.8, -32, .2, 2.1),
        (347.7, 66.9, 88.8, -29, .35, 1.7),
        (437, 89, 108.8, -33, .8, 2.1),
        (459.6, 44.9, 66.8, -31, 1.4, 2.4),
        (492.25, 108.9, 135.8, -28, .6, 2.9),
        (541.95, 44.9, 66.8, -33, 1.25, 2.1),
    ]:
        posicionar(pista, t, trecho(partitura, a, b, 1), db, ataque, cauda, limite=-12)


def pontuais(pista):
    sons = ler('music-32s-')
    fontes = {
        "pai": (.75, 1.15), "unha": (2.77, 3.2), "chaves": (4.3, 5.08),
        "chave": (5.3, 6.12), "sino": (7.9, 15.99), "tabua": (18.04, 18.9),
        "dentes": (22.05, 25.26), "clique": (22.05, 22.59), "caneca": (27.06, 27.7)
    }

    def gesto(t, nome, db, lado=0, vel=1, limite=-13):
        x = trecho(sons, *fontes[nome], vel)
        posicionar(pista, t, x, db, .012, .065, lado, limite)

    for t, resposta in [(1, 3.16), (48, None), (313, 315), (393.91, None)]:
        gesto(t, "pai", -31, -.08)
        gesto(t + .45, "pai", -32, -.08, 1.035)
        if resposta:
            gesto(resposta, "unha", -32, .11, 1.06)
    for t, db, lado, vel in [(60.9, -25, -.1, 1), (62.9, -30, .42, 1.19),
                              (64.9, -33, -.47, .89), (293.4, -23, 0, 1)]:
        gesto(t, "sino", db, lado, vel, -12)
    for item in [
        (70.6, "dentes", -37, -.26, 1.25), (82.75, "tabua", -32, -.28, .83),
        (117.21, "dentes", -29, .2), (151.2, "tabua", -32, .12, .83),
        (152.17, "clique", -34, .1, .87), (154, "chaves", -30, .14),
        (162.3, "chave", -33, .14), (173.93, "chaves", -29, .14, .9),
        (175.43, "chave", -33, .28, 1.05), (178.12, "clique", -37, -.05),
        (182.81, "caneca", -32, .11), (188.89, "caneca", -35, .09, 1.1),
        (193.86, "tabua", -34, -.17, .75), (198.28, "clique", -35, -.24),
        (200.59, "unha", -33, .2, .66), (212.93, "chave", -38, .08, .89),
        (253.88, "tabua", -35, .13, .77), (269.15, "dentes", -31, .08, .98),
        (273.61, "unha", -31, -.32, .44), (274.37, "unha", -32, .32, .5),
        (276.44, "chave", -30, -.11), (277.04, "tabua", -31, -.12, 1.12),
        (291.33, "tabua", -36, .04, .62), (297.49, "pai", -32, .17, .54),
        (341.5, "clique", -37, .25, .79), (346.53, "unha", -37, .25, .66),
        (362, "pai", -32, -.16, 1.2), (362.56, "pai", -32, .17, 1.29),
        (363.15, "caneca", -30, .12, 1.36), (369.95, "unha", -31, .23, .45),
        (385.1, "tabua", -35, -.17, .76), (418.68, "clique", -39, -.23, .88),
        (459.85, "caneca", -32, .08), (460.97, "caneca", -34, -.07, 1.06),
        (486.43, "tabua", -37, -.13, .91), (504.41, "tabua", -34, .07, .74),
        (531.45, "caneca", -31, .19), (539.91, "clique", -32, -.19, 1.19),
        (543.6, "pai", -36, .17, .82), (548.32, "tabua", -35, -.04, .79),
        (556.13, "caneca", -32, .08), (563.65, "caneca", -34, .09, 1.06),
    ]:
        gesto(*item)
    for i, t in enumerate([495.03, 495.65, 496.15, 516.9, 517.47, 541.2, 541.86, 542.55]):
        gesto(t, "unha", -35, -.08 if i % 2 else .08, .5 if i % 2 else .56)
    # O som seco da caneca ganha ressonância curta na forja.
    for i, t in enumerate([518.1, 518.72, 519.38, 545.1, 546, 565.31, 566.14, 568.2]):
        db = -34 if i < 3 else -42
        gesto(t, "caneca", db, -.33, 1.58 + .07*(i % 2))
        x = trecho(sons, 7.9, 9.7, 2.22 + .04*(i % 2))
        posicionar(pista, t, x, db-2, .01, .61, -.33, -17)


if __name__ == "__main__":
    montar()

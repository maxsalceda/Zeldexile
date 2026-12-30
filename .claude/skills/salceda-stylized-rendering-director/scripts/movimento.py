"""Movimento: mede se um gesto tem ritmo e se a marcha é de gente, a partir do que o jogo gravou.

Movimento mecânico deixa três marcas que número pega: tudo começa e para junto, a velocidade é
constante do começo ao fim, e o lado esquerdo é a cópia do direito. Este programa procura as três.
Ele não sabe se o gesto tem intenção nem personalidade: isso é do olho (C10 em references/rubrica.md).

Exemplos (da raiz do repositório):
  python .claude/skills/salceda-stylized-rendering-director/scripts/movimento.py marcha Builds/vis/<assunto>/antes/marcha-kaya/marcha-kaya.csv
  python .claude/skills/salceda-stylized-rendering-director/scripts/movimento.py gesto --trecho parar3 Builds/vis/<assunto>/antes/marcha-kaya/marcha-kaya.csv
  python .claude/skills/salceda-stylized-rendering-director/scripts/movimento.py ritmo --qps 24 --trecho 290-330 --regiao 0.3,0.2,0.7,0.9 --saida Builds/vis/<assunto>/ritmo.png Builds/vis/<assunto>/antes/impacto-kaya

marcha  lê o CSV do -zxgait (60 quadros por segundo, pista plana). Por ritmo (walk, trot, run, mix, mid):
        espelho    diferença entre o lado esquerdo e o direito meio passo depois, em % da amplitude da
                   junta. Zero é cópia; muito alto é manco. Mediana de ombro, cotovelo, quadril e joelho.
        ciclo      diferença entre um passo e o seguinte, em % da amplitude. Zero é laço idêntico.
        contra     correlação entre o giro da bacia e o do peito: perto de -1, um compensa o outro;
                   perto de +1, o tronco vira como uma tábua.
        bacia, cabeça   quanto sobem e descem, em cm.   duplo, voo: % do tempo com os dois pés no
                   chão, e com nenhum (sola a menos de 1 cm da pista).   sobe, desce: quadros que a bacia
                   leva para subir e para descer (iguais = sem peso).   Embaixo, o espelho junta por junta.
gesto   um trecho do mesmo CSV (arranque, stop, parar2, parar3...; stop vai até o fim da pista) ou --quadros A-B. Por junta: quando
        começa, quando vai mais rápido e quando assenta (s), a amplitude (graus) e pico/média da
        velocidade: 1 = velocidade constante; 1,5 a 2 = entra e sai macio; acima de 3 = estalo ou espera
        longa. "passa" é quanto a junta vai além
        de onde assenta, em graus: zero é parada sem passagem do ponto. "leque" é o tempo entre a primeira e a última junta: perto de zero, o corpo chega como
        um bloco. --colunas escolhe as juntas.
ritmo   quadros SEGUIDOS de câmera PARADA (ou --regiao que siga pouco o fundo): quanto a imagem muda
        de um quadro para o outro. Diz as pausas, o quadro mais rápido e o pico/média, e desenha a curva.
        Câmera que anda estraga a medida: o fundo entra na conta.

Compare sempre com a mesma captura no executável anterior. Os limites ainda não foram aprovados pelo dono.
"""
import argparse
import csv
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

from _comum import (abrir, arquivo_de_saida, conferir_entradas, da_raiz, ErroDeUso, expandir, fonte, gravar_json,
                    ler_regiao, ler_trecho, luminancia, mostrar, no_trecho, pulo_na_numeracao, rodar, salvar, so_quadros)

FIXOS = ("walk", "mix", "mid", "trot", "run")
PARES = ("arm", "elbow", "hip", "knee")
JUNTAS = "pelvisYaw,pelvisPitch,chestYaw,chestPitch,armL,armR,elbowL,elbowR,hipL,hipR,kneeL,kneeR,ankleL,ankleR"
QPS_GAIT = 60.0
SOLA_M = 0.010


def ler_csv(caminho):
    caminho = da_raiz(caminho)
    if not os.path.isfile(caminho):
        raise ErroDeUso(f"não achei o CSV {mostrar(caminho)}")
    with open(caminho, newline="", encoding="utf-8") as arquivo:
        linhas = list(csv.DictReader(arquivo))
    if not linhas or "seg" not in linhas[0] or "phase" not in linhas[0]:
        raise ErroDeUso(f"{mostrar(caminho)} não é o CSV do -zxgait (faltam as colunas seg e phase)")
    return linhas


def coluna(linhas, nome):
    if nome not in linhas[0]:
        raise ErroDeUso(f"coluna {nome} não existe no CSV")
    return np.array([float(l[nome] or "nan") for l in linhas])


def por_fase(fase, valor, casas=60):
    """O valor reamostrado em `casas` fases, um ciclo por linha. Só ciclos inteiros."""
    corrida = np.unwrap(fase * 2 * np.pi) / (2 * np.pi)
    primeiro, ultimo = int(np.ceil(corrida[0])), int(np.floor(corrida[-1]))
    if ultimo - primeiro < 2 or np.any(np.diff(corrida) <= 0):
        return None
    alvo = primeiro + np.arange((ultimo - primeiro) * casas) / casas
    return np.interp(alvo, corrida, valor).reshape(-1, casas)


def marcha(args):
    linhas = ler_csv(args.csv)
    saida = {}
    print(f"{'ritmo':6} {'m/s':>5} {'espelho%':>9} {'ciclo%':>7} {'contra':>7} {'bacia cm':>9} {'cabeça cm':>10} {'duplo%':>7} {'voo%':>5} {'sobe':>5} {'desce':>6}")
    for nome in FIXOS:
        trecho = [l for l in linhas if l["seg"] == nome]
        trecho = trecho[len(trecho) // 3:]  # o primeiro terço ainda é a troca de ritmo
        if not trecho:
            continue
        fase = coluna(trecho, "phase")
        espelho, ciclo = [], []
        for junta in PARES:
            e, d = (por_fase(fase, coluna(trecho, junta + lado)) for lado in "LR")
            if e is None:
                break
            amplitude = max(np.ptp(e.mean(0)), np.ptp(d.mean(0)), 1.0)
            oposto = np.roll(d.mean(0), d.shape[1] // 2)
            espelho.append(100 * np.sqrt(np.mean((e.mean(0) - oposto) ** 2)) / amplitude)
            ciclo.append(100 * np.sqrt(np.mean(np.diff(e, axis=0) ** 2)) / amplitude)
        if not espelho:
            print(f"{nome:6} menos de dois passos completos: sem medida")
            continue
        bacia, peito = coluna(trecho, "pelvisYaw"), coluna(trecho, "chestYaw")
        contra = float(np.corrcoef(bacia, peito)[0, 1]) if min(np.ptp(bacia), np.ptp(peito)) > 0.5 else float("nan")
        altura = por_fase(fase, coluna(trecho, "hipsY"))
        # Um ciclo tem dois passos: duas subidas e duas descidas.
        passo = np.diff(np.append(altura.mean(0), altura.mean(0)[0]))
        quadros = len(trecho) / max(1e-6, np.ptp(np.unwrap(fase * 2 * np.pi)) / (2 * np.pi))
        sobe = float((passo > 0).mean() * quadros / 2)
        no_chao = np.stack([coluna(trecho, "sole" + lado) < SOLA_M for lado in "LR"])
        dados = {"velocidade": float(coluna(trecho, "speed").mean()), "espelho": float(np.median(espelho)),
                 "ciclo": float(np.median(ciclo)), "contra": contra,
                 "bacia_cm": float(100 * np.ptp(coluna(trecho, "hipsY"))), "cabeca_cm": float(100 * np.ptp(coluna(trecho, "headY"))),
                 "duplo": float(100 * no_chao.all(0).mean()), "voo": float(100 * (~no_chao.any(0)).mean()),
                 "sobe": sobe, "desce": quadros / 2 - sobe, "espelho_por_junta": dict(zip(PARES, map(float, espelho)))}
        saida[nome] = dados
        print(f"{nome:6} {dados['velocidade']:5.2f} {dados['espelho']:9.1f} {dados['ciclo']:7.1f} {contra:7.2f} "
              f"{dados['bacia_cm']:9.1f} {dados['cabeca_cm']:10.1f} {dados['duplo']:7.0f} {dados['voo']:5.0f} {dados['sobe']:5.1f} {dados['desce']:6.1f}")
    if not saida:
        raise ErroDeUso("nenhum ritmo firme no CSV")
    print("espelho por junta (%): ombro, cotovelo, quadril, joelho")
    for nome, dados in saida.items():
        print(f"{nome:6} " + "  ".join(f"{v:5.1f}" for v in dados["espelho_por_junta"].values()))
    return saida


def passagem(valor):
    """Quanto a junta vai além do lugar onde termina, no sentido em que ia (graus)."""
    fim, ida = float(valor[-1]), float(valor[-1] - valor[0])
    return max(0.0, float(valor.max()) - fim if ida >= 0 else fim - float(valor.min()))


def curva(valor, qps):
    """Começo, quadro mais rápido e assentamento de uma junta, em segundos; amplitude; pico/média."""
    liso = np.convolve(np.pad(valor, 1, mode="edge"), [0.25, 0.5, 0.25], mode="valid")
    veloz = np.abs(np.diff(liso)) * qps
    pico = float(veloz.max())
    vivo = np.flatnonzero(veloz > 0.10 * pico)
    ativo = veloz[vivo[0]:vivo[-1] + 1]
    return {"comeca": vivo[0] / qps, "pico": int(veloz.argmax()) / qps, "assenta": (vivo[-1] + 1) / qps,
            "amplitude": float(np.ptp(valor)), "pico_media": pico / max(float(ativo.mean()), 1e-6),
            "passa": passagem(valor)}


def gesto(args):
    linhas = ler_csv(args.csv)
    if args.quadros:
        inicio, fim = ler_trecho(args.quadros)
        linhas = [l for l in linhas if inicio <= int(l["frame"]) <= fim]
    else:
        nomes = list(dict.fromkeys(l["seg"] for l in linhas))
        if args.trecho not in nomes:
            raise ErroDeUso(f"trecho {args.trecho} não existe; há: {', '.join(nomes)}")
        linhas = [l for l in linhas if l["seg"] == args.trecho]
    if len(linhas) < 8:
        raise ErroDeUso("menos de 8 quadros: não dá para medir um gesto")
    saida = {}
    print(f"{len(linhas)} quadros = {len(linhas) / QPS_GAIT:.2f} s")
    print(f"{'junta':12} {'começa':>7} {'pico':>6} {'assenta':>8} {'graus':>6} {'pico/média':>11} {'passa':>6}")
    for nome in args.colunas.split(","):
        valor = np.degrees(np.unwrap(np.radians(coluna(linhas, nome))))
        if np.ptp(valor) < args.minimo:
            print(f"{nome:12} parada (menos de {args.minimo:g} graus)")
            continue
        d = saida[nome] = curva(valor, QPS_GAIT)
        print(f"{nome:12} {d['comeca']:7.2f} {d['pico']:6.2f} {d['assenta']:8.2f} {d['amplitude']:6.1f} {d['pico_media']:11.1f} {d['passa']:6.1f}")
    if len(saida) > 1:
        leque = {k: max(d[k] for d in saida.values()) - min(d[k] for d in saida.values()) for k in ("comeca", "pico", "assenta")}
        print(f"leque: começa {leque['comeca']:.2f} s, pico {leque['pico']:.2f} s, assenta {leque['assenta']:.2f} s")
        if max(d["assenta"] for d in saida.values()) >= (len(linhas) - 1) / QPS_GAIT:
            print("AVISO: alguma junta ainda se mexia no último quadro; o assentamento é o fim do trecho, não do gesto")
        saida["leque"] = leque
    return saida


def ritmo(args):
    destino = arquivo_de_saida(args.saida, "--saida", imagem=True) if args.saida else None
    conferir_entradas(args.quadros)
    caminhos, _ = so_quadros(expandir(args.quadros), entradas=args.quadros)
    if args.trecho:
        caminhos = no_trecho(caminhos, ler_trecho(args.trecho))
    if len(caminhos) < 5:
        raise ErroDeUso("preciso de 5 quadros seguidos ou mais")
    anterior, muda = None, []
    for caminho in caminhos:
        y = luminancia(abrir(caminho))
        if args.regiao:
            _, (x0, y0, x1, y1) = ler_regiao(args.regiao, y.shape[1], y.shape[0])
            y = y[y0:y1, x0:x1]
        passo = max(1, y.shape[1] // 480)
        y = y[::passo, ::passo]
        if anterior is not None:
            if y.shape != anterior.shape:
                raise ErroDeUso("os quadros têm tamanhos diferentes")
            muda.append(100 * float(np.abs(y - anterior).mean()))
        anterior = y
    muda = np.array(muda)
    pico, media = float(muda.max()), float(muda.mean())
    parado = muda < 0.10 * pico
    pausas, inicio = [], None
    for i, p in enumerate(np.append(parado, False)):
        if p and inicio is None:
            inicio = i
        elif not p and inicio is not None:
            if i - inicio >= 2:
                pausas.append((inicio, i))
            inicio = None
    nomes = [os.path.basename(c) for c in caminhos]
    print(f"{len(caminhos)} quadros = {len(caminhos) / args.qps:.2f} s; mais rápido em {nomes[int(muda.argmax()) + 1]}; "
          f"pico/média {pico / max(media, 1e-9):.1f}")
    for a, b in pausas:
        print(f"  pausa de {(b - a) / args.qps:.2f} s: {nomes[a]} a {nomes[b]}")
    if not pausas:
        print("  nenhuma pausa (mudança abaixo de 10% do pico por 2 quadros ou mais)")
    pulo = pulo_na_numeracao(caminhos)
    if pulo:
        print(f"AVISO: a numeração muda de passo entre {pulo[0]} e {pulo[1]}: não são quadros seguidos")
    if destino:
        largura, altura = max(640, 12 * len(muda)), 260
        tela = Image.new("RGB", (largura, altura), (24, 24, 26))
        desenho = ImageDraw.Draw(tela)
        cada = largura / len(muda)
        for i, v in enumerate(muda):
            topo = altura - 24 - (altura - 60) * v / max(pico, 1e-9)
            desenho.rectangle((i * cada + 1, topo, (i + 1) * cada - 1, altura - 24), fill=(90, 96, 110) if parado[i] else (236, 164, 72))
        desenho.text((8, 6), "quanto a imagem muda a cada quadro (cinza = pausa)", fill=(230, 230, 230), font=fonte(15))
        desenho.text((8, altura - 21), nomes[0], fill=(180, 180, 180), font=fonte(12))
        desenho.text((largura - 8, altura - 21), nomes[-1], fill=(180, 180, 180), font=fonte(12), anchor="ra")
        salvar(tela, destino)
        print(f"curva em {mostrar(destino)}")
    return {"quadros": len(caminhos), "pico_media": pico / max(media, 1e-9), "mudanca": muda.tolist(),
            "pausas": [[nomes[a], nomes[b], (b - a) / args.qps] for a, b in pausas]}


def main():
    leitor = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    modos = leitor.add_subparsers(dest="modo", required=True)
    m = modos.add_parser("marcha", help="ritmos firmes do -zxgait")
    m.add_argument("csv")
    g = modos.add_parser("gesto", help="partida, parada ou outro trecho do -zxgait, junta por junta")
    g.add_argument("csv")
    g.add_argument("--trecho", default="parar3", help="nome na coluna seg (padrão: parar3)")
    g.add_argument("--quadros", help="A-B, números da coluna frame, no lugar do trecho")
    g.add_argument("--colunas", default=JUNTAS)
    g.add_argument("--minimo", type=float, default=3.0, help="graus abaixo dos quais a junta conta como parada")
    r = modos.add_parser("ritmo", help="quadros seguidos de câmera parada")
    r.add_argument("quadros", nargs="+")
    r.add_argument("--qps", type=float, required=True, help="quadros por segundo da sequência salva (bancada, seção 6)")
    r.add_argument("--trecho", help="A-B: só os quadros com esses números")
    r.add_argument("--regiao", help="x0,y0,x1,y1 (frações do quadro ou pixels)")
    r.add_argument("--saida", help="imagem com a curva")
    for modo in (m, g, r):
        modo.add_argument("--json", help="grava os números")
    args = leitor.parse_args()
    if args.modo == "ritmo" and args.qps <= 0:
        raise ErroDeUso("--qps precisa ser maior que zero")
    dados = {"marcha": marcha, "gesto": gesto, "ritmo": ritmo}[args.modo](args)
    if args.json:
        gravar_json(dados, args.json)
    return 0


if __name__ == "__main__":
    sys.exit(rodar(main))

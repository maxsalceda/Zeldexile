"""Estabilidade: clarões, estalos de um quadro e tremor numa sequência (combate, magia, clima).

Numa luta o olho precisa continuar lendo o herói e o inimigo. Três coisas tiram essa leitura
e nenhuma aparece numa foto só: a tela inteira piscando (clarão de impacto, raio, bloom), um
quadro que destoa dos vizinhos (transparências trocando de ordem, efeito que nasce e some no
mesmo quadro, troca seca de nível de detalhe) e a câmera sacudindo demais. Este programa mede
as três numa sequência de quadros SEGUIDOS, com qualquer câmera.

Exemplos (da raiz do repositório; caminho relativo parte da raiz, e fora do repositório, da pasta atual):
  python .claude/skills/salceda-stylized-rendering-director/scripts/estabilidade.py --qps 24 Builds/vis/<assunto>/depois/impacto
  python .claude/skills/salceda-stylized-rendering-director/scripts/estabilidade.py --qps 24 --saida Builds/vis/<assunto>/depois/impacto-estalos.jpg --json Builds/vis/<assunto>/depois/impacto-estabilidade.json "Builds/vis/<assunto>/depois/impacto/impacto-*.png"
  python .claude/skills/salceda-stylized-rendering-director/scripts/estabilidade.py --qps 24 --trecho 79-166 Builds/vis/<assunto>/depois/squall

--qps é quantos quadros do jogo cabem em 1 segundo NA SEQUÊNCIA SALVA: 24 nas sequências longas
do jogo (-zximpact, -zxduel, -zxfield, -zxgrove, -zxsky, -zxsquall), 30 no -zxarbusto (salva um
quadro sim, um não) e 60 no pomar correndo do -zxestavel (lido no código do jogo em 23/12/2026).
A tabela de todas fica em references/bancada.md.
Não servem: fotos espaçadas (as "-luta-NN" das criaturas, as fotos do -zxponto) e as amostras do
-zxestavel fora do pomar correndo, que são pares de vizinhos a cada 15 quadros. Entre uma foto e
outra passam muitos quadros e a medida conta o que houve entre elas. Quando a numeração dos
quadros muda de passo (000, 001, 015, ...), o programa avisa.

Quadros: arquivos, pastas ou curingas, na ordem do nome. Imagem que não é quadro (nome terminado
em -mapa, -lado, -zoom, -pisca, -marcado, -paleta, -estalos ou começado por folha-) fica de fora,
avisando: o mapa que o -zxestavel grava na mesma pasta entrava na sequência e virava clarão e
salto de luz. --tudo inclui. --trecho 79-166 mede só os quadros com esses números no nome.

Corte dentro da sequência (troca seca de câmera, de hora ou de clima, como no -zxsky e no
-zxsquall) conta como salto de luz e como estalo, e não é defeito: meça um bloco por vez com
--trecho. O programa diz entre quais quadros ficou o maior salto, para ver se foi um corte.

O que sai:
  clarões/s   maior número de clarões em 1 segundo, na tela inteira e na pior de 12 regiões (grade
              de 4 x 3; cada uma tem 8% da tela, perto da área que as normas de acessibilidade
              usam). Um clarão é um par de mudanças opostas de luminância de 10% ou mais, com o
              lado escuro abaixo de 0,8; o limite das normas é 3 por segundo. O gosto do dono é
              "nada piscando": mire em 1 ou menos fora do golpe em si. Um clarão forte e bem menor
              que uma região ainda pode passar sem ser contado: olhe a sequência.
  estalos     quadros que diferem dos dois vizinhos enquanto os vizinhos se parecem. São os
              suspeitos de piscada de um quadro: abra cada um ao lado dos vizinhos.
  tremor      deslocamento do quadro inteiro entre vizinhos, em pixels (mediana, p95, maior) e
              quantas vezes ele inverteu de sentido. Com câmera que passeia ou corta de uma vista
              para outra, o deslocamento é o próprio passeio; o que acusa sacudida são as inversões.
  salto de luz  maior mudança da luminância média entre dois quadros seguidos, e entre quais.
Compare sempre com a mesma sequência no executável anterior; o valor sozinho depende da cena.
"""
import argparse
import os
import sys

import numpy as np
from PIL import Image

from _comum import (ErroDeUso, abrir, arquivo_de_saida, conferir_entradas, expandir, gravar_json, lado_a_lado,
                    ler_trecho, mostrar, no_trecho, para_pil, pulo_na_numeracao, reduzir, rodar, rotular, salvar,
                    so_quadros)


def luminancia_relativa(rgb):
    """Luminância relativa (0 a 1) a partir do valor de tela, desfazendo a curva sRGB."""
    linear = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    return linear[..., 0] * 0.2126 + linear[..., 1] * 0.7152 + linear[..., 2] * 0.0722


def transicoes(serie, delta=0.10, escuro=0.80):
    """Índices em que a luminância sobe ou desce `delta` ou mais, com o lado escuro abaixo de `escuro`."""
    saida, sentido, baixo, alto = [], 0, serie[0], serie[0]
    for i in range(1, len(serie)):
        v = serie[i]
        if sentido <= 0:
            baixo = min(baixo, v)
            if v - baixo >= delta and baixo < escuro:
                saida.append(i)
                sentido, alto = 1, v
                continue
        if sentido >= 0:
            alto = max(alto, v)
            if alto - v >= delta and v < escuro:
                saida.append(i)
                sentido, baixo = -1, v
    return saida


def claroes_por_segundo(serie, qps):
    marcas = np.asarray(transicoes(serie), dtype=np.int64)
    melhor = 0
    for t in marcas:
        melhor = max(melhor, int(((marcas >= t) & (marcas < t + qps)).sum()) // 2)
    return melhor


def deslocamento(a, b):
    """(dy, dx) do quadro inteiro entre a e b, por correlação de fase."""
    fa = np.fft.rfft2(a - a.mean())
    fb = np.fft.rfft2(b - b.mean())
    cruz = fa * np.conj(fb)
    cruz /= np.maximum(np.abs(cruz), 1e-9)
    mapa = np.fft.irfft2(cruz, s=a.shape)
    y, x = np.unravel_index(int(np.argmax(mapa)), mapa.shape)
    if y > a.shape[0] // 2:
        y -= a.shape[0]
    if x > a.shape[1] // 2:
        x -= a.shape[1]
    return int(y), int(x)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("quadros", nargs="+", help="arquivos, pastas ou curingas, em ordem")
    ap.add_argument("--qps", type=float, required=True, help="quadros por segundo de jogo na sequência salva")
    ap.add_argument("--saida", help="arquivo .jpg ou .png com os piores estalos ao lado dos vizinhos "
                                    "(dê um nome terminado em -estalos; sem estalo, nada é gravado)")
    ap.add_argument("--estalo", type=float, default=0.012, help="quanto um quadro precisa destoar (0 a 1)")
    ap.add_argument("--trecho", help="INICIO-FIM: só os quadros cujo número no nome fica nesse intervalo")
    ap.add_argument("--tudo", action="store_true", help="mede também os arquivos que não são quadro (mapas, folhas)")
    ap.add_argument("--json", help="grava os números neste arquivo")
    args = ap.parse_args()

    if args.qps <= 0:
        raise ErroDeUso("--qps pede um número positivo (24 nas sequências longas do jogo)")
    trecho = ler_trecho(args.trecho) if args.trecho else None
    destino = arquivo_de_saida(args.saida, "--saida", imagem=True) if args.saida else None
    if args.json:
        arquivo_de_saida(args.json, "--json")
    conferir_entradas(args.quadros)
    caminhos, fora = so_quadros(expandir(args.quadros), args.tudo)
    if trecho:
        caminhos = no_trecho(caminhos, trecho)
    if len(caminhos) < 4:
        raise ErroDeUso(f"preciso de pelo menos 4 quadros seguidos e achei {len(caminhos)}"
                        + (f" no trecho {trecho[0]}-{trecho[1]}" if trecho else "")
                        + (f" ({len(fora)} de relatório ficaram de fora; --tudo inclui)" if fora else ""))
    largura_medida = 400
    linhas_grade, colunas_grade = 3, 4
    nomes_linha, nomes_coluna = ("alto", "meio", "baixo"), ("esquerda", "centro-esquerda", "centro-direita", "direita")
    series = {"tela": []}
    for r in range(linhas_grade):
        for c in range(colunas_grade):
            series[f"{nomes_linha[r]} {nomes_coluna[c]}"] = []
    pequenos, escala, tamanho = [], 1.0, None
    for caminho in caminhos:
        with Image.open(caminho) as imagem:
            if tamanho is None:
                tamanho = imagem.size
            elif imagem.size != tamanho:
                raise ErroDeUso(f"{mostrar(caminho)} tem {imagem.width}x{imagem.height} e o primeiro quadro tem "
                                f"{tamanho[0]}x{tamanho[1]}; todos os quadros precisam ser iguais")
            imagem = imagem.convert("RGB")
            escala = imagem.width / float(largura_medida)
            menor = imagem.resize((largura_medida, max(1, round(imagem.height / escala))), Image.BOX)
        y = luminancia_relativa(np.asarray(menor, dtype=np.float32) / 255.0)
        series["tela"].append(float(y.mean()))
        for r in range(linhas_grade):
            for c in range(colunas_grade):
                bloco = y[r * y.shape[0] // linhas_grade:(r + 1) * y.shape[0] // linhas_grade,
                          c * y.shape[1] // colunas_grade:(c + 1) * y.shape[1] // colunas_grade]
                series[f"{nomes_linha[r]} {nomes_coluna[c]}"].append(float(bloco.mean()))
        pequenos.append(y)
    pilha = np.stack(pequenos)

    claroes = {nome: claroes_por_segundo(serie, int(round(args.qps))) for nome, serie in series.items()}
    degraus = np.abs(np.diff(series["tela"]))
    salto, onde_salto = float(degraus.max()), int(degraus.argmax())
    salto_entre = [os.path.basename(caminhos[onde_salto]), os.path.basename(caminhos[onde_salto + 1])]

    vizinho = np.abs(pilha[1:] - pilha[:-1]).mean(axis=(1, 2))
    pulando = np.abs(pilha[2:] - pilha[:-2]).mean(axis=(1, 2))
    nota = np.minimum(vizinho[:-1], vizinho[1:]) - pulando  # nota[i] é do quadro i + 1
    estalos = [(float(nota[i]), i + 1) for i in range(len(nota)) if nota[i] > args.estalo]
    estalos.sort(reverse=True)

    passos = [deslocamento(pilha[i], pilha[i + 1]) for i in range(len(pilha) - 1)]
    modulo = np.array([np.hypot(dy, dx) for dy, dx in passos]) * escala
    inversoes = 0
    for i in range(1, len(passos)):
        (ay, ax), (by, bx) = passos[i - 1], passos[i]
        if (ay * by + ax * bx) < 0 and np.hypot(ay, ax) >= 1 and np.hypot(by, bx) >= 1:
            inversoes += 1

    segundos = len(caminhos) / args.qps
    print(f"{len(caminhos)} quadros = {segundos:.1f} s de jogo a {args.qps:g} quadros por segundo")
    regiao_pior = max((k for k in claroes if k != "tela"), key=lambda k: claroes[k])
    pior = max(claroes.values())
    print(f"clarões/s: tela {claroes['tela']}; pior região ({regiao_pior}) {claroes[regiao_pior]}"
          + ("   <-- acima do limite de 3" if pior > 3 else "   (acima de 1: confira se é só o golpe)" if pior > 1 else ""))
    print(f"salto de luz: {salto * 100:.1f}% entre dois quadros seguidos ({salto_entre[0]} e {salto_entre[1]})")
    print(f"tremor: mediana {np.median(modulo):.1f} px, p95 {np.percentile(modulo, 95):.1f} px, "
          f"maior {modulo.max():.1f} px, {inversoes} inversões de sentido")
    if estalos:
        print(f"estalos: {len(estalos)} quadro(s) destoam dos vizinhos. Os piores:")
        for valor, indice in estalos[:8]:
            print(f"  {os.path.basename(caminhos[indice])}  (nota {valor * 100:.1f})")
    else:
        print("estalos: nenhum quadro destoa dos dois vizinhos")
    avisos = []
    pulo = pulo_na_numeracao(caminhos)
    if pulo:
        avisos.append(f"a numeração muda de passo entre {pulo[0]} e {pulo[1]}: não são quadros seguidos, e clarões, "
                      "estalos e tremor contam o que se passou entre eles; esta medida só vale em sequência")
    for aviso in avisos:
        print("AVISO: " + aviso)

    if destino and estalos:
        faixas = []
        for valor, indice in estalos[:4]:
            trio = []
            for j in (indice - 1, indice, indice + 1):
                quadro = reduzir(para_pil(abrir(caminhos[j])), 420)
                trio.append(rotular(quadro, os.path.basename(caminhos[j]) + ("  <-- estalo" if j == indice else ""), 13))
            faixas.append(lado_a_lado(trio))
        folha = Image.new("RGB", (max(f.width for f in faixas), sum(f.height + 6 for f in faixas)), (18, 18, 18))
        y = 0
        for faixa in faixas:
            folha.paste(faixa, (0, y))
            y += faixa.height + 6
        salvar(folha, destino)
        print(f"piores estalos em {mostrar(destino)}")
    elif destino:
        print("sem estalos: nenhuma folha gravada")
    if args.json:
        gravar_json({"quadros": len(caminhos), "primeiro": os.path.basename(caminhos[0]),
                     "ultimo": os.path.basename(caminhos[-1]), "qps": args.qps, "claroes_por_segundo": claroes,
                     "salto_de_luz": salto, "salto_de_luz_entre": salto_entre,
                     "tremor_px": {"mediana": float(np.median(modulo)),
                                   "p95": float(np.percentile(modulo, 95)), "maior": float(modulo.max()),
                                   "inversoes": inversoes},
                     "estalos": [{"quadro": os.path.basename(caminhos[i]), "nota": v} for v, i in estalos],
                     "avisos": avisos, "fora": [os.path.basename(c) for c in fora]}, args.json)
    return 0


if __name__ == "__main__":
    sys.exit(rodar(main))

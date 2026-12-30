"""Xadrez: acha pontilhado de pixel PARADO numa foto (a copa "em xadrez", a troca de versão em tela de arame).

A troca de nível de detalhe por dissolução recorta o objeto com um ruído fixo na tela. Com a
câmera parada o recorte não se mexe: cintilacao.py e o -zxestavel medem o que muda no tempo
e não acusam nada, e o olho vê uma copa pontilhada ao lado de copas limpas. Este programa
mede esse defeito numa foto só.

Exemplos (da raiz do repositório; caminho relativo parte da raiz, e fora do repositório, da pasta atual):
  python .claude/skills/salceda-stylized-rendering-director/scripts/xadrez.py --regiao pomar=0,0.25,1,0.38 --saida Builds/vis/<assunto>/antes/vale-xadrez-mapa.jpg Builds/Windows/shot-vale.png
  python .claude/skills/salceda-stylized-rendering-director/scripts/xadrez.py --saida Builds/vis/<assunto>/xadrez --json Builds/vis/<assunto>/depois/xadrez.json Builds/vis/<assunto>/depois/matriz

A conta: um "ponto solto" é o pixel mais claro (ou mais escuro) que os quatro vizinhos de
cima, de baixo e dos lados, todos, por mais que --degrau de luminância. Linha fina, borda de
figura e talo de capim não contam, porque nelas o pixel tem vizinho igual a ele. Tabuleiro
de xadrez perfeito dá 100% de pontos soltos; dissolução por ruído dá de 6% a 8%; folhagem
limpa, capim e pele ficam abaixo de 1%.

O que sai, por imagem e por região:
  xadrez %  quanto da região tem o padrão: área em que pelo menos --limiar dos pixels de uma
            janela de --lado x --lado são pontos soltos. É o número que acusa.
  pontos %  pontos soltos na região inteira (sobe também com detalhe fino espalhado)
  máximo %  a janela mais pontilhada, e onde ela fica (célula da grade 3 x 3 e pixel x,y)

Leia o mapa (--saida) antes de culpar a troca de versão, porque também é ponto solto:
  texto pequeno da HUD e do console   foto de `-zxponto` (ordem `foto`) não tem HUD; na foto do
                                      jogo, marque --regiao fora dela
  gota de chuva, estrela, faísca, vaga-lume, flor de 1 pixel ao longe   detalhe legítimo
O que o programa não vê: padrão de 2 pixels ou mais, listra regular, e nada que só apareça em
movimento (isso é cintilacao.py e estabilidade.py). Use a foto no tamanho em que o jogo a
gravou: reduzir ou ampliar apaga ou inventa o padrão. PNG ou JPEG servem (a medida do pomar
mudou menos de 1 ponto com JPEG de qualidade 75 a 95).

Aceita várias imagens, pastas e curingas; as mesmas --regiao valem para todas, então só
junte fotos de mesmo enquadramento. Imagem de relatório (nome terminado em -mapa, -lado,
-zoom, -pisca, -marcado, -paleta, -estalos ou começado por folha-) que venha de pasta ou
curinga fica de fora, avisando; --tudo inclui. Com uma imagem, --saida é um arquivo .jpg ou
.png e --json recebe {"regioes"}; com várias, --saida é uma pasta (sai <nome>-xadrez-mapa.jpg
por imagem) e --json recebe uma lista de {"imagem", "caminho", "regioes"}.

O valor absoluto depende da cena. Vale a comparação: a mesma foto, do mesmo ponto e hora, no
build de antes e no de depois; ou, na mesma foto, uma região contra a outra.
"""
import argparse
import os
import sys

import numpy as np

from _comum import (ErroDeUso, abrir, arquivo_de_saida, celula_da_grade, gravar_json, imagens_da_chamada,
                    ler_regiao, luminancia, media_em_caixa, mostrar, para_pil, rodar, rotular, saidas_por_imagem,
                    salvar, sobrepor_calor)


def pontos_soltos(y, degrau):
    """Verdadeiro no pixel mais claro, ou mais escuro, que os quatro vizinhos diretos por mais que `degrau`."""
    borda = np.pad(y, 1, mode="edge")  # na borda o pixel se compara consigo mesmo e nunca conta
    vizinhos = np.stack([borda[:-2, 1:-1], borda[2:, 1:-1], borda[1:-1, :-2], borda[1:-1, 2:]])
    return ((y - vizinhos.max(axis=0)) > degrau) | ((vizinhos.min(axis=0) - y) > degrau)


def medir_imagem(caminho, args, destino):
    """Mede as regiões de uma imagem, imprime a tabela e grava o mapa. Devolve os números."""
    rgb = abrir(caminho)
    altura, largura = rgb.shape[:2]
    if min(altura, largura) < args.lado:
        raise ErroDeUso(f"{mostrar(caminho)} tem {largura}x{altura} e é menor que a janela de {args.lado} pixels")
    pontos = pontos_soltos(luminancia(rgb), args.degrau)
    densidade = media_em_caixa(pontos.astype(np.float32), args.lado)

    regioes = [("quadro inteiro", (0, 0, largura, altura))]
    if args.regiao:
        regioes = [ler_regiao(texto, largura, altura) for texto in args.regiao]

    print("| região | xadrez % | pontos % | máximo % | onde |")
    print("|---|---|---|---|---|")
    medidas = {}
    for nome, (x0, y0, x1, y1) in regioes:
        recorte = densidade[y0:y1, x0:x1]
        linha, coluna = np.unravel_index(int(recorte.argmax()), recorte.shape)
        px, py = x0 + int(coluna), y0 + int(linha)
        maximo = float(recorte.max())
        onde = f"{celula_da_grade(px, py, largura, altura)} ({px},{py})" if maximo > 0 else "-"
        medidas[nome] = {
            "xadrez": float((recorte >= args.limiar).mean()) * 100.0,
            "pontos": float(pontos[y0:y1, x0:x1].mean()) * 100.0,
            "maximo": maximo * 100.0,
            "onde": [px, py] if maximo > 0 else None,
            "caixa": [x0, y0, x1, y1],
        }
        m = medidas[nome]
        print(f"| {nome} | {m['xadrez']:.2f} | {m['pontos']:.2f} | {m['maximo']:.0f} | {onde} |")

    if destino:
        # calor cheio onde a janela tem o dobro do limiar; o limiar fica no laranja
        mapa = para_pil(sobrepor_calor(rgb, densidade / (2.0 * args.limiar)))
        primeira = next(iter(medidas))
        rotular(mapa, f"xadrez {medidas[primeira]['xadrez']:.2f}% em {primeira}"
                      f" (degrau {args.degrau:g}, janela {args.lado}, limiar {args.limiar:g})")
        salvar(mapa, destino, 92)
        print(f"\nmapa em {mostrar(destino)} (quanto mais claro, mais pontilhado)")
    return {"regioes": medidas}


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("imagens", nargs="+", help="arquivos, pastas ou curingas")
    ap.add_argument("--regiao", action="append", default=[], help="nome=x0,y0,x1,y1 (fração ou pixel); pode repetir")
    ap.add_argument("--degrau", type=float, default=0.06,
                    help="diferença mínima de luminância (0 a 1) entre o ponto e os quatro vizinhos (padrão 0.06)")
    ap.add_argument("--lado", type=int, default=9, help="lado da janela, em pixels, ímpar (padrão 9)")
    ap.add_argument("--limiar", type=float, default=0.10,
                    help="fração de pontos soltos na janela a partir da qual ela conta como xadrez (padrão 0.10)")
    ap.add_argument("--saida", help="o mapa: arquivo .jpg ou .png (uma imagem) ou pasta "
                                    "(várias: <nome>-xadrez-mapa.jpg)")
    ap.add_argument("--json", help="grava os números neste arquivo (com várias imagens, uma lista)")
    ap.add_argument("--tudo", action="store_true", help="mede também imagem de relatório vinda de pasta ou curinga")
    args = ap.parse_args()

    if not 0.0 < args.degrau < 1.0:
        raise ErroDeUso("--degrau pede um número entre 0 e 1 (por exemplo 0.06)")
    if args.lado < 3 or args.lado % 2 == 0:
        raise ErroDeUso("--lado pede um número ímpar a partir de 3 (por exemplo 9)")
    if not 0.0 < args.limiar <= 1.0:
        raise ErroDeUso("--limiar pede uma fração acima de 0 e até 1 (por exemplo 0.10)")
    caminhos = imagens_da_chamada(args.imagens, args.tudo)
    destinos = saidas_por_imagem(args.saida, caminhos, "-xadrez-mapa")
    if args.json:
        arquivo_de_saida(args.json, "--json")

    varias = len(caminhos) > 1
    lista = []
    for caminho, destino in zip(caminhos, destinos):
        if varias:
            print(f"\n## {mostrar(caminho)}")
        medida = medir_imagem(caminho, args, destino)
        lista.append({"imagem": os.path.basename(caminho), "caminho": mostrar(caminho), **medida})
    if args.json:
        gravar_json(lista if varias else {"regioes": lista[0]["regioes"]}, args.json)
    return 0


if __name__ == "__main__":
    sys.exit(rodar(main))

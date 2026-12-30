"""Contorno: estima a espessura, em pixels de tela, dos traços escuros de uma região.

O traço do personagem precisa ter espessura parecida na tela de perto e de longe: grosso
demais de longe vira borrão, fino demais some e pisca. Este programa mede o traço numa
região da captura para comparar distâncias, heróis e versões.

Exemplos (da raiz do repositório; caminho relativo parte da raiz, e fora do repositório, da pasta atual):
  python .claude/skills/salceda-stylized-rendering-director/scripts/contorno.py --regiao heroi=0.486,0.452,0.514,0.560 --json Builds/vis/<assunto>/antes/traco-15m.json Builds/vis/<assunto>/antes/traco-kaya/traco-kaya-traco-15m.png
  python .claude/skills/salceda-stylized-rendering-director/scripts/contorno.py --regiao heroi=0.486,0.452,0.514,0.560 --saida Builds/vis/<assunto>/traco-15m --json Builds/vis/<assunto>/traco-15m.json Builds/vis/<assunto>/antes/traco-kaya/traco-kaya-traco-15m.png Builds/vis/<assunto>/depois/traco-kaya/traco-kaya-traco-15m.png

Aceita várias imagens, pastas e curingas: sai uma seção por imagem, e as mesmas --regiao
valem para todas. Por isso só junte numa chamada fotos de mesmo enquadramento (a mesma
distância no antes e no depois, nos dois heróis). O roteiro de traço traz uma caixa por
distância: cada distância é uma chamada. Imagem de relatório (nome terminado em -marcado,
-lado, -zoom, -mapa, -pisca, -paleta, -estalos ou começado por folha-) que venha de pasta
ou curinga fica de fora, avisando; --tudo inclui.

Com uma imagem, --saida é um arquivo .jpg ou .png e --json recebe {região: números}. Com
várias, --saida é uma pasta (sai <nome>-marcado.jpg por imagem) e --json recebe uma lista
de {"imagem", "caminho", "regioes"}.

Como mede: um pixel é traço quando é escuro (--escuro) e mais escuro que a vizinhança
(--contraste, numa janela de 9 pixels). Para cada pixel de traço toma o menor comprimento
entre a carreira horizontal e a vertical que o contém. Traço inclinado sai até 1,4 vez
mais grosso do que é: compare medidas de capturas parecidas, não leia o número como régua.
Manchas escuras largas (cabelo preto, sombra chapada) ficam de fora por --maximo.
A medida conta carreiras inteiras: a menor largura que ela dá é 1 pixel. Traço mais fino
que isso só clareia; quando clareia a ponto de sair de --escuro ou de --contraste, o que
cai é o traço %, não a mediana. Para ver se o traço afinou de longe, leia o traço %.

O que sai:
  mediana, p10, p90  espessura em pixels
  traco_pct          quanto da região é traço (cai quando o contorno some)
"""
import argparse
import os
import sys

import numpy as np
from PIL import Image

from _comum import (ErroDeUso, abrir, arquivo_de_saida, gravar_json, imagens_da_chamada, lado_a_lado,
                    ler_regiao, luminancia, media_em_caixa, mostrar, para_pil, rodar, saidas_por_imagem,
                    salvar)


def carreiras(mascara):
    """Para cada pixel verdadeiro, o comprimento da carreira horizontal que o contém."""
    altura, largura = mascara.shape
    comprimento = np.zeros(mascara.shape, dtype=np.int32)
    for y in range(altura):
        linha = mascara[y]
        if not linha.any():
            continue
        borda = np.diff(np.concatenate(([0], linha.astype(np.int8), [0])))
        inicios = np.nonzero(borda == 1)[0]
        fins = np.nonzero(borda == -1)[0]
        for inicio, fim in zip(inicios, fins):
            comprimento[y, inicio:fim] = fim - inicio
    return comprimento


def medir(rgb, escuro, contraste, maximo):
    y = luminancia(rgb)
    vizinhanca = media_em_caixa(y, 9)
    mascara = (y < escuro) & (y < vizinhanca - contraste)
    horizontal = carreiras(mascara)
    vertical = carreiras(mascara.T).T
    espessura = np.minimum(horizontal, vertical)
    traco = mascara & (espessura <= maximo) & (espessura > 0)
    valores = espessura[traco]
    if valores.size < 20:
        return None, traco
    return {
        "mediana": float(np.median(valores)),
        "p10": float(np.percentile(valores, 10)),
        "p90": float(np.percentile(valores, 90)),
        "media": float(valores.mean()),
        "traco_pct": float(traco.mean() * 100.0),
        "pixels": int(valores.size),
    }, traco


def medir_imagem(caminho, args, destino):
    """Mede as regiões de uma imagem, imprime a tabela e grava a imagem marcada. Devolve {região: números}."""
    rgb = abrir(caminho)
    altura, largura = rgb.shape[:2]
    regioes = [ler_regiao(t, largura, altura) for t in args.regiao] or [("quadro inteiro", (0, 0, largura, altura))]

    print("| região | tamanho | mediana px | p10 | p90 | traço % |")
    print("|---|---|---|---|---|---|")
    saida, primeira = {}, None
    for nome, (x0, y0, x1, y1) in regioes:
        recorte = rgb[y0:y1, x0:x1]
        medida, traco = medir(recorte, args.escuro, args.contraste, args.maximo)
        if primeira is None:
            primeira = (recorte, traco)
        saida[nome] = medida
        if medida is None:
            print(f"| {nome} | {x1 - x0}x{y1 - y0} | sem traço mensurável | - | - | - |")
        else:
            print(f"| {nome} | {x1 - x0}x{y1 - y0} | {medida['mediana']:.1f} | {medida['p10']:.1f} | "
                  f"{medida['p90']:.1f} | {medida['traco_pct']:.2f} |")

    if destino:
        recorte, traco = primeira
        marcado = recorte.copy()
        marcado[traco] = marcado[traco] * 0.25 + np.array([1.0, 0.1, 0.8], dtype=np.float32) * 0.75
        fator = max(1, min(6, 1200 // max(1, recorte.shape[1])))

        def ampliar(v):
            imagem = para_pil(v)
            return imagem.resize((imagem.width * fator, imagem.height * fator), Image.NEAREST)

        salvar(lado_a_lado([ampliar(recorte), ampliar(marcado)]), destino, 92)
        print(f"região e traço marcado (rosa) em {mostrar(destino)}, ampliados {fator}x")
    return saida


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("imagens", nargs="+", help="arquivos, pastas ou curingas")
    ap.add_argument("--regiao", action="append", default=[], help="nome=x0,y0,x1,y1 (fração ou pixel); pode repetir")
    ap.add_argument("--escuro", type=float, default=0.30, help="luminância abaixo da qual pode ser traço")
    ap.add_argument("--contraste", type=float, default=0.10, help="quanto mais escuro que a vizinhança")
    ap.add_argument("--maximo", type=int, default=14, help="espessura acima disto não é traço, é mancha")
    ap.add_argument("--saida", help="a primeira região ampliada, com o traço marcado: arquivo .jpg ou .png "
                                    "(uma imagem) ou pasta (várias: <nome>-marcado.jpg)")
    ap.add_argument("--json", help="grava os números neste arquivo (com várias imagens, uma lista)")
    ap.add_argument("--tudo", action="store_true", help="mede também imagem de relatório vinda de pasta ou curinga")
    args = ap.parse_args()

    if args.maximo < 1:
        raise ErroDeUso("--maximo pede pelo menos 1 pixel")
    caminhos = imagens_da_chamada(args.imagens, args.tudo)
    destinos = saidas_por_imagem(args.saida, caminhos, "-marcado")
    if args.json:
        arquivo_de_saida(args.json, "--json")

    varias = len(caminhos) > 1
    lista = []
    for caminho, destino in zip(caminhos, destinos):
        if varias:
            print(f"\n## {mostrar(caminho)}")
        lista.append({"imagem": os.path.basename(caminho), "caminho": mostrar(caminho),
                      "regioes": medir_imagem(caminho, args, destino)})
    if args.json:
        gravar_json(lista if varias else lista[0]["regioes"], args.json)
    return 0


if __name__ == "__main__":
    sys.exit(rodar(main))

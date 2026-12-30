"""Paleta: cores dominantes, cor da sombra e cor da luz de um quadro ou de regiões dele.

Serve para conferir coerência cromática com número: o personagem e o cenário dividem a
mesma família de sombra? O herói se separa do fundo em luminância? A chuva lavou a cor
de tudo por igual ou só do cenário?

Exemplos (da raiz do repositório; caminho relativo parte da raiz, e fora do repositório, da pasta atual):
  python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --saida Builds/vis/<assunto>/captura-paleta.jpg Builds/vis/<assunto>/depois/captura.png
  python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --regiao heroi=0.462,0.364,0.538,0.668 --regiao mundo=0,0.35,1,1 --json Builds/vis/<assunto>/antes/cor.json Builds/vis/<assunto>/antes/cor-kaya/cor-kaya-cor-limpo-1000.png
  python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --saida Builds/vis/<assunto>/paletas --json Builds/vis/<assunto>/matriz.json Builds/vis/<assunto>/depois/matriz

Aceita várias imagens, pastas e curingas: sai uma seção por imagem, e as mesmas --regiao
valem para todas. Por isso só junte numa chamada fotos de mesmo enquadramento: uma caixa
marcada para a vista fixa cai fora do herói na foto tirada com a câmera do jogo, e a linha
sai sem aviso com a cor do que estiver ali. Na dúvida, grave --saida e olhe a miniatura de
cada região. Imagem de relatório (nome terminado em -paleta, -marcado, -lado, -zoom, -mapa,
-pisca, -estalos ou começado por folha-) que venha de pasta ou curinga fica de fora,
avisando; --tudo inclui.

Com uma imagem, --saida é um arquivo .jpg ou .png e --json recebe {"regioes", "comparacoes"}.
Com várias, --saida é uma pasta (sai <nome>-paleta.jpg por imagem) e --json recebe uma lista
de {"imagem", "caminho", "regioes", "comparacoes"}.

Para cada região sai:
  dominantes  as cores mais presentes e a fatia de cada uma
  sombra/luz  cor média do quarto mais escuro e do quarto mais claro, com o matiz em graus
  sat, y50    saturação média e luminância mediana
  y05..y95    faixa de luminância (o quanto a região usa do preto ao branco)
Com duas ou mais regiões, compara a primeira com as outras:
  d_matiz_sombra  distância entre os matizes das sombras (0 a 180 graus)
  razao_sat       saturação da primeira dividida pela da outra
  separacao_y     diferença entre as luminâncias medianas (leitura da figura sobre o fundo)
Matiz de cor quase cinza (saturação abaixo de 0,08) não quer dizer nada: sai como "-".
"""
import argparse
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

from _comum import (ErroDeUso, abrir, arquivo_de_saida, distancia_matiz, em_hex, fonte, gravar_json,
                    imagens_da_chamada, ler_regiao, luminancia, matiz_graus, mostrar, para_pil, rodar,
                    saidas_por_imagem, salvar, saturacao_valor)


def dominantes(pixels, k, semente=7):
    """k-médias pequeno e repetível sobre uma amostra dos pixels."""
    gerador = np.random.default_rng(semente)
    if len(pixels) > 20000:
        pixels = pixels[gerador.choice(len(pixels), 20000, replace=False)]
    k = max(1, min(k, len(np.unique((pixels * 31).astype(np.int32), axis=0))))
    centros = pixels[gerador.choice(len(pixels), k, replace=False)].copy()
    rotulos = np.zeros(len(pixels), dtype=np.int32)
    for _ in range(16):
        distancias = ((pixels[:, None, :] - centros[None, :, :]) ** 2).sum(axis=2)
        rotulos = distancias.argmin(axis=1)
        for indice in range(k):
            grupo = pixels[rotulos == indice]
            if len(grupo):
                centros[indice] = grupo.mean(axis=0)
    fatias = np.bincount(rotulos, minlength=k) / float(len(pixels))
    ordem = np.argsort(-fatias)
    return [(centros[i], float(fatias[i])) for i in ordem if fatias[i] > 0.01]


def cor_e_matiz(cor):
    saturacao = float(cor.max() - cor.min()) / max(float(cor.max()), 1e-6)
    return em_hex(cor), (matiz_graus(cor) if saturacao >= 0.08 else None), saturacao


def analisar(rgb, k):
    pixels = rgb.reshape(-1, 3)
    y = luminancia(rgb).reshape(-1)
    saturacao, _ = saturacao_valor(rgb)
    y25, y75 = np.percentile(y, [25, 75])
    sombra = pixels[y <= y25].mean(axis=0)
    luz = pixels[y >= y75].mean(axis=0)
    hex_s, matiz_s, _ = cor_e_matiz(sombra)
    hex_l, matiz_l, _ = cor_e_matiz(luz)
    return {
        "dominantes": [{"cor": em_hex(c), "fatia": f} for c, f in dominantes(pixels, k)],
        "sombra": hex_s, "matiz_sombra": matiz_s,
        "luz": hex_l, "matiz_luz": matiz_l,
        "sat": float(saturacao.mean()),
        "y05": float(np.percentile(y, 5)), "y50": float(np.percentile(y, 50)), "y95": float(np.percentile(y, 95)),
    }


def texto_matiz(valor):
    return "-" if valor is None else f"{valor:.0f}"


def desenhar(regioes, caminho):
    letra = fonte(15)
    altura_linha, largura = 96, 1100
    tela = Image.new("RGB", (largura, altura_linha * len(regioes) + 8), (24, 24, 24))
    desenho = ImageDraw.Draw(tela)
    for indice, (nome, recorte, dados) in enumerate(regioes):
        y = indice * altura_linha + 6
        miniatura = para_pil(recorte)
        miniatura.thumbnail((150, altura_linha - 12))
        tela.paste(miniatura, (6, y))
        desenho.text((166, y), nome, fill=(255, 255, 255), font=letra)
        x = 166
        for dominante in dados["dominantes"]:
            comprimento = max(8, int(dominante["fatia"] * 560))
            desenho.rectangle((x, y + 24, x + comprimento, y + 64), fill=dominante["cor"])
            x += comprimento
        desenho.text((166, y + 68), f"sat {dados['sat']:.2f}  y {dados['y05']:.2f}/{dados['y50']:.2f}/{dados['y95']:.2f}",
                     fill=(200, 200, 200), font=letra)
        for deslocamento, chave, rotulo in ((760, "sombra", "sombra"), (930, "luz", "luz")):
            desenho.rectangle((deslocamento, y + 24, deslocamento + 150, y + 64), fill=dados[chave])
            desenho.text((deslocamento, y), f"{rotulo} {dados[chave]}", fill=(255, 255, 255), font=letra)
    salvar(tela, caminho, 92)


def medir_imagem(caminho, args, destino):
    """Mede as regiões de uma imagem, imprime as tabelas e grava as faixas. Devolve os números."""
    rgb = abrir(caminho)
    altura, largura = rgb.shape[:2]
    regioes = []
    if args.regiao:
        for texto in args.regiao:
            nome, (x0, y0, x1, y1) = ler_regiao(texto, largura, altura)
            recorte = rgb[y0:y1, x0:x1]
            regioes.append((nome, recorte, analisar(recorte, args.cores)))
    else:
        regioes.append(("quadro inteiro", rgb, analisar(rgb, args.cores)))

    print("| região | dominantes | sombra (matiz) | luz (matiz) | sat | y05 / y50 / y95 |")
    print("|---|---|---|---|---|---|")
    for nome, _, d in regioes:
        cores = " ".join(f"{c['cor']} {c['fatia'] * 100:.0f}%" for c in d["dominantes"][:5])
        print(f"| {nome} | {cores} | {d['sombra']} ({texto_matiz(d['matiz_sombra'])}) | "
              f"{d['luz']} ({texto_matiz(d['matiz_luz'])}) | {d['sat']:.2f} | "
              f"{d['y05']:.2f} / {d['y50']:.2f} / {d['y95']:.2f} |")

    comparacoes = []
    if len(regioes) > 1:
        nome_a, _, a = regioes[0]
        print(f"\n| {nome_a} contra | d_matiz_sombra | razao_sat | separacao_y |")
        print("|---|---|---|---|")
        for nome_b, _, b in regioes[1:]:
            d_matiz = (distancia_matiz(a["matiz_sombra"], b["matiz_sombra"])
                       if a["matiz_sombra"] is not None and b["matiz_sombra"] is not None else None)
            razao = a["sat"] / max(b["sat"], 1e-6)
            separacao = a["y50"] - b["y50"]
            comparacoes.append({"a": nome_a, "b": nome_b, "d_matiz_sombra": d_matiz,
                                "razao_sat": razao, "separacao_y": separacao})
            print(f"| {nome_b} | {texto_matiz(d_matiz)} | {razao:.2f} | {separacao:+.2f} |")

    if destino:
        desenhar(regioes, destino)
        print(f"\nfaixas de cor em {mostrar(destino)}")
    return {"regioes": {n: d for n, _, d in regioes}, "comparacoes": comparacoes}


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("imagens", nargs="+", help="arquivos, pastas ou curingas")
    ap.add_argument("--regiao", action="append", default=[], help="nome=x0,y0,x1,y1 (fração ou pixel); pode repetir")
    ap.add_argument("--cores", type=int, default=6, help="quantas cores dominantes procurar")
    ap.add_argument("--saida", help="as faixas de cor: arquivo .jpg ou .png (uma imagem) ou pasta "
                                    "(várias: <nome>-paleta.jpg)")
    ap.add_argument("--json", help="grava os números neste arquivo (com várias imagens, uma lista)")
    ap.add_argument("--tudo", action="store_true", help="mede também imagem de relatório vinda de pasta ou curinga")
    args = ap.parse_args()

    if args.cores < 1:
        raise ErroDeUso("--cores pede pelo menos 1")
    caminhos = imagens_da_chamada(args.imagens, args.tudo)
    destinos = saidas_por_imagem(args.saida, caminhos, "-paleta")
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
        gravar_json(lista if varias else {"regioes": lista[0]["regioes"], "comparacoes": lista[0]["comparacoes"]},
                    args.json)
    return 0


if __name__ == "__main__":
    sys.exit(rodar(main))

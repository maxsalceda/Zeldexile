"""Folha de contato: junta várias capturas numa imagem só, com o nome de cada uma.

Serve para olhar muitos quadros de uma vez (uma sequência de luta, as quatro horas
do dia, os dois heróis) sem abrir arquivo por arquivo.

Exemplos (da raiz do repositório; caminho relativo parte da raiz, e fora do repositório, da pasta atual):
  python .claude/skills/salceda-stylized-rendering-director/scripts/folha.py --saida Builds/vis/<assunto>/folha-horas.jpg "Builds/vis/<assunto>/depois/hora-*.png"
  python .claude/skills/salceda-stylized-rendering-director/scripts/folha.py --saida Builds/vis/<assunto>/folha-luta.jpg --colunas 6 --largura 400 Builds/vis/<assunto>/depois/luta
  python .claude/skills/salceda-stylized-rendering-director/scripts/folha.py --saida Builds/vis/<assunto>/folha-par.jpg --recorte 0.43,0.30,0.57,0.70 Builds/vis/<assunto>/antes/rosto.png Builds/vis/<assunto>/depois/rosto.png

O rótulo é o nome do arquivo sem a extensão. Quando dois arquivos têm o mesmo nome (a
foto de antes e a de depois), o rótulo leva a pasta que os separa: "antes/rosto" e
"depois/rosto".
Dê à folha um nome começado por "folha-": cintilacao.py e estabilidade.py deixam esses
arquivos de fora quando recebem a pasta inteira.

--recorte corta todos os quadros na mesma caixa antes de montar. Recorte menor que
--largura é ampliado um número inteiro de vezes, sem suavizar, para ver o pixel como
ele é; recorte maior é reduzido para --largura.
"""
import argparse
import os
import sys

from PIL import Image

from _comum import (ErroDeUso, arquivo_de_saida, conferir_entradas, expandir, ler_regiao, mostrar,
                    reduzir, rodar, rotular, rotulos, salvar)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("imagens", nargs="+", help="arquivos, pastas ou curingas")
    ap.add_argument("--saida", required=True, help="arquivo .jpg ou .png da folha")
    ap.add_argument("--colunas", type=int, default=0, help="0 = escolher sozinho")
    ap.add_argument("--largura", type=int, default=520, help="largura de cada quadro na folha")
    ap.add_argument("--recorte", help="x0,y0,x1,y1 em fração ou pixel: corta todos os quadros antes")
    ap.add_argument("--sem-nome", action="store_true", help="não escreve o rótulo em cima de cada quadro")
    args = ap.parse_args()

    if args.colunas < 0:
        raise ErroDeUso("--colunas pede 0 (escolher sozinho) ou um número positivo")
    if args.largura < 8:
        raise ErroDeUso("--largura pede pelo menos 8 pixels")
    destino = arquivo_de_saida(args.saida, "--saida", imagem=True)
    conferir_entradas(args.imagens)
    caminhos = expandir(args.imagens)
    mesma = os.path.normcase(os.path.abspath(destino))
    if any(os.path.normcase(os.path.abspath(c)) == mesma for c in caminhos):
        # a folha de uma rodada anterior, na mesma pasta dos quadros, não entra na folha nova
        caminhos = [c for c in caminhos if os.path.normcase(os.path.abspath(c)) != mesma]
        print(f"aviso: {mostrar(destino)} é a própria saída e ficou de fora", file=sys.stderr)
    if not caminhos:
        raise ErroDeUso("nenhuma imagem encontrada")

    colunas = args.colunas or (1 if len(caminhos) == 1 else 2 if len(caminhos) <= 4 else 3 if len(caminhos) <= 9 else 4)
    quadros = []
    for caminho, rotulo in zip(caminhos, rotulos(caminhos)):
        with Image.open(caminho) as imagem:
            imagem = imagem.convert("RGB")
            if args.recorte:
                _, (x0, y0, x1, y1) = ler_regiao(args.recorte, imagem.width, imagem.height)
                imagem = imagem.crop((x0, y0, x1, y1))
            if imagem.width < args.largura:
                # recorte pequeno: amplia sem suavizar, para ver o pixel como ele é
                fator = max(1, args.largura // imagem.width)
                imagem = imagem.resize((imagem.width * fator, imagem.height * fator), Image.NEAREST)
            quadro = reduzir(imagem, args.largura)
            if not args.sem_nome:
                rotular(quadro, rotulo, 14)
            quadros.append(quadro)

    espaco = 6
    largura_celula = max(q.width for q in quadros)
    altura_celula = max(q.height for q in quadros)
    linhas = (len(quadros) + colunas - 1) // colunas
    folha = Image.new("RGB", (colunas * largura_celula + (colunas - 1) * espaco,
                              linhas * altura_celula + (linhas - 1) * espaco), (18, 18, 18))
    for indice, quadro in enumerate(quadros):
        x = (indice % colunas) * (largura_celula + espaco)
        y = (indice // colunas) * (altura_celula + espaco)
        folha.paste(quadro, (x, y))

    salvar(folha, destino, 88)
    print(f"{len(quadros)} quadros em {mostrar(destino)} ({folha.width} x {folha.height})")
    return 0


if __name__ == "__main__":
    sys.exit(rodar(main))

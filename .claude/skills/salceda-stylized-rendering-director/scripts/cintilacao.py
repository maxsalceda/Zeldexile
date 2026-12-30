"""Cintilação: mede o quanto cada pixel pisca numa sequência de quadros de CÂMERA PARADA.

Folha recortada, grama fina, contorno distante e brilho estreito piscam em movimento
e uma foto parada nunca mostra isso. Com 4 ou mais quadros seguidos da mesma câmera
dá para separar o que balança (muda devagar, num sentido) do que pisca (vai e volta).

Exemplos (da raiz do repositório; caminho relativo parte da raiz, e fora do repositório, da pasta atual):
  python .claude/skills/salceda-stylized-rendering-director/scripts/cintilacao.py --saida Builds/vis/<assunto>/depois/arbusto-andar-pisca.jpg --regiao moita=<caixa fora do herói> "Builds/vis/<assunto>/depois/arbusto/arbusto-andar-*.png"
  python .claude/skills/salceda-stylized-rendering-director/scripts/cintilacao.py --json Builds/vis/<assunto>/depois/pomar-parado.json --regiao copas=0,0,1,0.5 --regiao chao=0,0.6,1,1 "Builds/vis/<assunto>/depois/estavel/estavel-pomar-parado-[0-9]*.jpg"

Que sequência serve (lido no código do jogo em 23/12/2026; a tabela fica em references/bancada.md):
  -zxarbusto, <nome>-andar-000..149       câmera fixa, de lado, 150 quadros seguidos. É a única sequência
                                          longa de câmera parada. O herói anda pelo quadro: meça com
                                          --regiao fora dele.
  -zxestavel, <nome>-<lugar>-parado-NNN   câmera parada, mas são pares de vizinhos a cada 15 quadros
                                          (8 por lugar): leitura grosseira, não uma sequência. O
                                          programa avisa quando a numeração muda de passo.
  -zxgrove, -zxsky, o resto do -zxestavel a câmera anda ou gira: a medida não vale e o programa avisa.
                                          Para essas, estabilidade.py.

Quadros: arquivos, pastas ou curingas. Imagem que não é quadro (nome terminado em -mapa, -lado,
-zoom, -pisca, -marcado, -paleta, -estalos ou começado por folha-) fica de fora, avisando: o mapa
que o -zxestavel grava na mesma pasta tem o tamanho dos quadros e estragava a medida calado.
--tudo inclui. --trecho 79-166 mede só os quadros com esses números no nome.

O que sai:
  desvio    desvio padrão da luminância no tempo, média dos pixels (x100)
  p95       o mesmo, no pixel do percentil 95 (x100)
  instavel  % de pixels cuja luminância varia mais que 2 x --amplitude ao longo da sequência
  pisca     % de pixels que vão e voltam (2 ou mais inversões acima de --amplitude)
"pisca" é o número que acusa cintilação; "instavel" sobe também com movimento legítimo
(vento, água, bicho andando). Compare sempre com a mesma medida no build anterior: o
valor absoluto depende da cena, a diferença entre antes e depois é o que vale.

Se a câmera se mexeu entre os quadros, quase tudo muda e a medida não vale: o programa avisa
quando metade dos pixels varia mais que 0,06 (limite fixo, não segue --amplitude).

A memória não cresce com o número de quadros: cada quadro entra na conta e é solto.
"""
import argparse
import os
import sys

import numpy as np

from _comum import (ErroDeUso, abrir, arquivo_de_saida, celula_da_grade, conferir_entradas, expandir,
                    gravar_json, ler_regiao, ler_trecho, luminancia, mostrar, no_trecho, pulo_na_numeracao,
                    rodar, salvar, so_quadros, sobrepor_calor)

# Metade dos pixels variando mais que isto quer dizer câmera, hora ou clima mudando. É fixo: se
# seguisse --amplitude, uma amplitude baixa acusava a câmera numa cena em que só o vento mexe.
LIMITE_DE_CAMERA = 0.06


class Medidor:
    """Acumula a sequência quadro a quadro, sem guardar a pilha de quadros nem a de diferenças."""

    def __init__(self, amplitude):
        self.amplitude = amplitude
        self.quadros = 0

    def juntar(self, y):
        """y: luminância de um quadro, [altura, largura], float32."""
        dobro = y.astype(np.float64)
        if self.quadros == 0:
            self.soma, self.soma2 = dobro.copy(), dobro * dobro
            self.menor, self.maior = y.copy(), y.copy()
            self.inversoes = np.zeros(y.shape, dtype=np.int16)
            self.ultimo = np.zeros(y.shape, dtype=np.int8)
        else:
            self.soma += dobro
            self.soma2 += dobro * dobro
            np.minimum(self.menor, y, out=self.menor)
            np.maximum(self.maior, y, out=self.maior)
            passo = y - self.anterior
            sentido = (passo > self.amplitude).astype(np.int8) - (passo < -self.amplitude).astype(np.int8)
            self.inversoes += (sentido != 0) & (self.ultimo != 0) & (sentido != self.ultimo)
            self.ultimo = np.where(sentido != 0, sentido, self.ultimo)
        self.anterior = y
        self.quadros += 1

    def fechar(self):
        """Devolve desvio, faixa, inversões e quantas inversões contam como piscar."""
        media = self.soma / self.quadros
        variancia = np.maximum(self.soma2 / self.quadros - media * media, 0.0)
        desvio = np.sqrt(variancia).astype(np.float32)
        minimo = 2 if self.quadros >= 4 else 1
        return desvio, self.maior - self.menor, self.inversoes, minimo


def medir(pilha, amplitude):
    """pilha: quadros de luminância [quadros, altura, largura], ou qualquer coisa que os entregue um a um."""
    medidor = Medidor(amplitude)
    for quadro in pilha:
        medidor.juntar(np.asarray(quadro, dtype=np.float32))
    return medidor.fechar()


def resumo(desvio, faixa, inversoes, minimo, amplitude):
    return {
        "desvio_x100": float(desvio.mean() * 100.0),
        "p95_x100": float(np.percentile(desvio, 95) * 100.0),
        "instavel_pct": float((faixa > 2.0 * amplitude).mean() * 100.0),
        "pisca_pct": float((inversoes >= minimo).mean() * 100.0),
    }


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("quadros", nargs="+", help="3 ou mais quadros seguidos da mesma câmera: arquivos, pastas ou curingas")
    ap.add_argument("--saida", help="arquivo .jpg ou .png com o mapa de onde pisca (dê um nome terminado em -pisca)")
    ap.add_argument("--regiao", action="append", default=[], help="nome=x0,y0,x1,y1 (fração ou pixel); pode repetir")
    ap.add_argument("--amplitude", type=float, default=0.06, help="salto de luminância (0 a 1) que conta")
    ap.add_argument("--trecho", help="INICIO-FIM: só os quadros cujo número no nome fica nesse intervalo")
    ap.add_argument("--tudo", action="store_true", help="mede também os arquivos que não são quadro (mapas, folhas)")
    ap.add_argument("--json", help="grava os números neste arquivo")
    args = ap.parse_args()

    if not 0.0 < args.amplitude < 1.0:
        raise ErroDeUso("--amplitude pede um número entre 0 e 1 (0,06 é o padrão)")
    trecho = ler_trecho(args.trecho) if args.trecho else None
    destino = arquivo_de_saida(args.saida, "--saida", imagem=True) if args.saida else None
    if args.json:
        arquivo_de_saida(args.json, "--json")
    conferir_entradas(args.quadros)
    caminhos, fora = so_quadros(expandir(args.quadros), args.tudo)
    if trecho:
        caminhos = no_trecho(caminhos, trecho)
    if len(caminhos) < 3:
        raise ErroDeUso(f"preciso de pelo menos 3 quadros da mesma câmera e achei {len(caminhos)}"
                        + (f" no trecho {trecho[0]}-{trecho[1]}" if trecho else "")
                        + (f" ({len(fora)} de relatório ficaram de fora; --tudo inclui)" if fora else ""))

    medidor = Medidor(args.amplitude)
    primeiro = None
    for caminho in caminhos:
        quadro = abrir(caminho)
        if primeiro is None:
            primeiro = quadro
        elif quadro.shape != primeiro.shape:
            raise ErroDeUso(f"{mostrar(caminho)} tem {quadro.shape[1]}x{quadro.shape[0]} e o primeiro quadro tem "
                            f"{primeiro.shape[1]}x{primeiro.shape[0]}; todos os quadros precisam ser iguais")
        medidor.juntar(luminancia(quadro))
    altura, largura = primeiro.shape[:2]

    desvio, faixa, inversoes, minimo = medidor.fechar()
    saida = {"quadros": len(caminhos), "primeiro": os.path.basename(caminhos[0]),
             "ultimo": os.path.basename(caminhos[-1]), "amplitude": args.amplitude,
             "tudo": resumo(desvio, faixa, inversoes, minimo, args.amplitude), "regioes": {}, "avisos": [],
             "fora": [os.path.basename(c) for c in fora]}

    parado = float(np.median(faixa))
    if parado > LIMITE_DE_CAMERA:
        saida["avisos"].append(
            f"metade dos pixels variou mais que {LIMITE_DE_CAMERA:.2f}: a câmera (ou a luz) mudou entre os quadros; "
            "esta medida só vale com câmera, hora e clima parados")
    pulo = pulo_na_numeracao(caminhos)
    if pulo:
        saida["avisos"].append(
            f"a numeração muda de passo entre {pulo[0]} e {pulo[1]}: não são quadros seguidos; "
            "leia como amostra grosseira, não como sequência")

    for texto in args.regiao:
        nome, (x0, y0, x1, y1) = ler_regiao(texto, largura, altura)
        saida["regioes"][nome] = resumo(desvio[y0:y1, x0:x1], faixa[y0:y1, x0:x1],
                                        inversoes[y0:y1, x0:x1], minimo, args.amplitude)

    # onde mais pisca, em palavras
    pisca = inversoes >= minimo
    passo_y, passo_x = altura / 3.0, largura / 3.0
    celulas = []
    for linha in range(3):
        for coluna in range(3):
            trecho_da_tela = pisca[int(linha * passo_y):int((linha + 1) * passo_y),
                                   int(coluna * passo_x):int((coluna + 1) * passo_x)]
            celulas.append((float(trecho_da_tela.mean() * 100.0),
                            celula_da_grade((coluna + 0.5) * passo_x, (linha + 0.5) * passo_y, largura, altura)))
    saida["onde_pisca"] = [f"{nome} {valor:.2f}%" for valor, nome in sorted(celulas, reverse=True)[:3]]

    print(f"{len(caminhos)} quadros, {largura} x {altura}, amplitude {args.amplitude:.2f}")
    print("| região | desvio x100 | p95 x100 | instável % | pisca % |")
    print("|---|---|---|---|---|")
    for nome, r in [("quadro inteiro", saida["tudo"])] + list(saida["regioes"].items()):
        print(f"| {nome} | {r['desvio_x100']:.2f} | {r['p95_x100']:.2f} | {r['instavel_pct']:.2f} | {r['pisca_pct']:.2f} |")
    print("onde mais pisca: " + ", ".join(saida["onde_pisca"]))
    for aviso in saida["avisos"]:
        print("AVISO: " + aviso)

    if destino:
        calor = np.clip(inversoes / float(max(2, minimo + 1)), 0.0, 1.0) * 0.7 + np.clip(desvio * 6.0, 0.0, 1.0) * 0.3
        salvar(sobrepor_calor(primeiro, calor), destino, 90)
        print(f"mapa em {mostrar(destino)} (claro = pisca)")
    if args.json:
        gravar_json(saida, args.json)
    return 0


if __name__ == "__main__":
    sys.exit(rodar(main))

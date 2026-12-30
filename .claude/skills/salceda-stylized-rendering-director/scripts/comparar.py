"""Antes e depois: compara capturas de mesmo nome em duas pastas (ou dois arquivos).

Para cada par diz QUANTO mudou e ONDE, e salva uma imagem "antes | depois | diferença".
Sem isto, "ficou melhor" é impressão; com isto, dá para ver se a mudança entrou no
executável, se ficou onde devia e se estragou outra parte do quadro.

Exemplos, da raiz do repositório (caminho relativo parte da raiz; fora do repositório, da pasta atual):
  python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --saida Builds/vis/<assunto>/comparacao
  python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --filtro traco-25m --regiao 0.492,0.471,0.508,0.536 --saida Builds/vis/<assunto>/comparacao/traco-25m
  python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes a.png --depois b.png --piso a-2.png --saida Builds/vis/<assunto>/comparacao

O par casa pelo nome do arquivo sem a extensão (a mesma foto em .png de um lado e .jpg do outro
forma par). Antes, depois e piso precisam do mesmo nome de captura e do mesmo --herois da bateria:
"traco-kaya-traco-25m" não casa com "traco-traco-25m". Com --antes e --depois em arquivo, os dois
formam o par, com o nome que tiverem. Toda imagem das pastas entra: folha, traço marcado ou
faixa de paleta guardada junto das capturas aparece na tabela como mais um par. Só a pasta de
saída deste programa fica de fora.

--piso é uma SEGUNDA captura do build antigo. O jogo tem vento, água e partículas, então
duas capturas iguais nunca saem idênticas; o piso mede essa variação natural (antes contra
piso) e o relatório passa a marcar só o que muda além dela. Sem piso, fumaça, fogo e aves
saem como "mudou". Piso que não casa com nenhum par é avisado e o veredito sai sem piso.
Com antes, depois e piso em arquivo, o piso é medido direto, sem olhar o nome.

--regiao x0,y0,x1,y1 compara só uma caixa do quadro (frações de 0 a 1, ou pixels): antes,
depois e piso são recortados antes de medir e a imagem lado a lado mostra o recorte ampliado.
É o caminho para figura pequena (herói a 15 m ou mais, um traço): no quadro inteiro ela muda
tão poucos pixels que o veredito sai "IGUAL" ou "dentro da variação natural". Medido em
23/12/2026 nas fotos de traço de Builds/vis/base, com o herói inteiro trocado (Kaya por Anahí):
a 25 e a 40 m o quadro inteiro saiu "dentro da variação natural" e a caixa do roteiro, "mudou".
A caixa vem no comentário de cada foto do roteiro. Uma caixa por rodada: use --filtro para
escolher a foto e uma --saida por caixa.

Colunas do relatório:
  dif%     diferença média por canal, em % da escala (0 = idêntico)
  mudou%   pixels cuja diferença passa de --limiar
  piso     as mesmas duas medidas entre o antes e o piso
  ssim     semelhança de estrutura na luminância (1 = idêntico)
  d_luz    luminância média depois menos antes (clareou > 0)
  d_sat    saturação média depois menos antes
  onde     células da grade 3 x 3 que mais mudaram (com --regiao, a grade é a da caixa)

Veredito (olha mudou%, dif%, d_luz, d_sat e ssim):
  sem piso  IGUAL só se mudou% < 0,02, dif% < 0,10, |d_luz| < 0,004 e |d_sat| < 0,006;
            senão, mudou
  com piso  mudou se alguma medida passar do piso com folga: mudou% > piso x 1,5 + 0,05,
            dif% > piso x 2 + 0,10, |d_luz| > |piso| + 0,004, |d_sat| > |piso| + 0,006 ou
            ssim < ssim do piso - 0,01. Senão, dentro da variação natural (ou IGUAL, quando
            também cabe na regra sem piso)
"mudou" vem com as medidas que passaram do limite. Mudança leve no quadro inteiro (grade de
cor, névoa, exposição) não move o mudou%: ela aparece em dif%, d_luz e d_sat.
"""
import argparse
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, UnidentifiedImageError

from _comum import (EXTENSOES, ErroDeUso, abrir, celula_da_grade, da_raiz, expandir, fonte, lado_a_lado,
                    ler_regiao, luminancia, mostrar, ordem_natural, para_pil, reduzir, rodar, salvar,
                    saturacao_valor, sobrepor_calor)

IGUAL = "IGUAL"
DENTRO = "dentro da variação natural"
MUDOU = "mudou"
ROTULO = {"mudou_pct": "mudou%", "dif_pct": "dif%", "d_luz": "d_luz", "d_sat": "d_sat", "ssim": "ssim"}
# Abaixo de tudo isto o par é IGUAL. Medido em 23/12/2026 com o mesmo executável duas vezes (13
# pares de Builds/vis/aa): dif% até 0,063, d_luz 0,0000 e d_sat até 0,0001; só o mudou% sobe
# (até 0,364), onde há fumaça, fogo ou ave.
SEM_PISO = {"mudou_pct": 0.02, "dif_pct": 0.10, "d_luz": 0.004, "d_sat": 0.006}


def ssim_em_blocos(a, b, lado=8):
    """SSIM da luminância em blocos de 8 x 8 sem sobreposição. Simples e bastante para comparar."""
    h = (a.shape[0] // lado) * lado
    w = (a.shape[1] // lado) * lado
    if h == 0 or w == 0:
        return 1.0
    def blocos(v):
        return v[:h, :w].reshape(h // lado, lado, w // lado, lado).transpose(0, 2, 1, 3).reshape(-1, lado * lado)
    ba, bb = blocos(a), blocos(b)
    ma, mb = ba.mean(axis=1), bb.mean(axis=1)
    va, vb = ba.var(axis=1), bb.var(axis=1)
    cov = ((ba - ma[:, None]) * (bb - mb[:, None])).mean(axis=1)
    c1, c2 = 0.01 ** 2, 0.03 ** 2
    valor = ((2 * ma * mb + c1) * (2 * cov + c2)) / ((ma ** 2 + mb ** 2 + c1) * (va + vb + c2))
    return float(valor.mean())


def medir(antes, depois, limiar):
    diferenca = np.abs(antes - depois)
    por_pixel = diferenca.max(axis=-1)
    mudou = por_pixel > limiar
    ya, yb = luminancia(antes), luminancia(depois)
    sa, _ = saturacao_valor(antes)
    sb, _ = saturacao_valor(depois)
    altura, largura = por_pixel.shape
    resultado = {
        "dif_pct": float(diferenca.mean() * 100.0),
        "mudou_pct": float(mudou.mean() * 100.0),
        "ssim": ssim_em_blocos(ya, yb),
        "d_luz": float(yb.mean() - ya.mean()),
        "d_sat": float(sb.mean() - sa.mean()),
        "caixa": None,
        "onde": [],
    }
    if mudou.any():
        ys, xs = np.nonzero(mudou)
        resultado["caixa"] = [int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1]
        celulas = {}
        passo_y, passo_x = altura / 3.0, largura / 3.0
        for linha in range(3):
            for coluna in range(3):
                trecho = mudou[int(linha * passo_y):int((linha + 1) * passo_y),
                               int(coluna * passo_x):int((coluna + 1) * passo_x)]
                if trecho.size:
                    nome = celula_da_grade((coluna + 0.5) * passo_x, (linha + 0.5) * passo_y, largura, altura)
                    celulas[nome] = float(trecho.mean() * 100.0)
        mais = sorted(celulas.items(), key=lambda par: -par[1])[:3]
        resultado["onde"] = [f"{nome} {valor:.0f}%" for nome, valor in mais if valor >= 0.5]
    return resultado, por_pixel


def julgar(medida, piso):
    """Veredito, as medidas que passaram do limite e os limites usados.

    Olha as cinco medidas, não só o mudou%: uma exposição 4% mais clara não leva nenhum pixel
    além do --limiar, mas mexe em dif%, d_luz e d_sat.
    """
    acima = [chave for chave, limite in SEM_PISO.items() if abs(medida[chave]) >= limite]
    if not piso:
        return (MUDOU if acima else IGUAL), acima, dict(SEM_PISO)
    limites = {"mudou_pct": piso["mudou_pct"] * 1.5 + 0.05,
               "dif_pct": piso["dif_pct"] * 2.0 + 0.10,
               "d_luz": abs(piso["d_luz"]) + 0.004,
               "d_sat": abs(piso["d_sat"]) + 0.006,
               "ssim": piso["ssim"] - 0.01}
    passou = [chave for chave in SEM_PISO if abs(medida[chave]) > limites[chave]]
    if medida["ssim"] < limites["ssim"]:
        passou.append("ssim")
    if passou:
        return MUDOU, passou, limites
    return (DENTRO if acima else IGUAL), [], limites


def mesma_pasta(a, b):
    return os.path.normcase(os.path.abspath(a)) == os.path.normcase(os.path.abspath(b))


def saida_do_comparar(pasta):
    return (os.path.isfile(os.path.join(pasta, "relatorio.json"))
            and os.path.isfile(os.path.join(pasta, "relatorio.md")))


def listar(entrada, saida, de_fora):
    """Imagens de uma pasta e das subpastas dela (a bateria guarda cada captura numa subpasta).

    A chave é o caminho dentro da pasta, sem a extensão. Subpasta que é saída deste programa
    (a de agora, ou uma com relatorio.json e relatorio.md) fica de fora: os -lado.jpg e
    -zoom.jpg dela virariam captura na rodada seguinte. Não dá para tirar pelo nome, porque o
    jogo salva captura de verdade terminada em -lado (o -zxqueda grava <nome>-1-lado.png).
    """
    achados = {}

    def guardar(chave, caminho):
        outro = achados.get(chave)
        if outro and not mesma_pasta(outro, caminho):
            fica, sai = (outro, caminho) if outro.lower().endswith(".png") else (caminho, outro)
            print(f"aviso: {os.path.basename(sai)} e {os.path.basename(fica)} têm o mesmo nome; "
                  f"usei {os.path.basename(fica)}", file=sys.stderr)
            caminho = fica
        achados[chave] = caminho

    if os.path.isdir(entrada):
        for pasta, subpastas, nomes in os.walk(entrada):
            for sub in list(subpastas):
                inteira = os.path.join(pasta, sub)
                if mesma_pasta(inteira, saida) or saida_do_comparar(inteira):
                    subpastas.remove(sub)
                    de_fora.append(inteira)
            for nome in sorted(nomes):
                if nome.lower().endswith(EXTENSOES):
                    caminho = os.path.join(pasta, nome)
                    relativo = os.path.relpath(caminho, entrada).replace(os.sep, "/")
                    guardar(os.path.splitext(relativo)[0].lower(), caminho)
    else:
        for caminho in expandir([entrada]):
            guardar(os.path.splitext(os.path.basename(caminho))[0].lower(), caminho)
    return achados


def casar(lista_a, lista_b):
    """Casa pela chave inteira; o que sobra, pelo nome do arquivo, quando ele é único dos dois lados.

    A segunda passada serve a quem dá a pasta da rodada de um lado e a pasta de uma captura (ou
    um arquivo) do outro. Devolve os pares (chave do primeiro lado, caminho, caminho) e as sobras.
    """
    pares = [(chave, lista_a[chave], lista_b[chave]) for chave in lista_a if chave in lista_b]
    resto_a = {chave: caminho for chave, caminho in lista_a.items() if chave not in lista_b}
    resto_b = {chave: caminho for chave, caminho in lista_b.items() if chave not in lista_a}

    def por_nome(resto):
        nomes = {}
        for chave in resto:
            nomes.setdefault(chave.rsplit("/", 1)[-1], []).append(chave)
        return {nome: chaves[0] for nome, chaves in nomes.items() if len(chaves) == 1}

    nomes_a, nomes_b = por_nome(resto_a), por_nome(resto_b)
    for nome, chave_a in nomes_a.items():
        if nome in nomes_b:
            pares.append((chave_a, resto_a.pop(chave_a), resto_b.pop(nomes_b[nome])))
    pares.sort(key=lambda par: ordem_natural(par[0]))
    return pares, resto_a, resto_b


def com_titulo(imagem, texto):
    """Rótulo numa faixa acima da imagem, para não tapar um recorte pequeno."""
    letra = fonte(16)
    caixa = ImageDraw.Draw(imagem).textbbox((0, 0), texto, font=letra)
    faixa = caixa[3] + 8
    tela = Image.new("RGB", (max(imagem.width, caixa[2] + 10), imagem.height + faixa), (0, 0, 0))
    ImageDraw.Draw(tela).text((5, 3), texto, fill=(255, 255, 255), font=letra)
    tela.paste(imagem, (0, faixa))
    return tela


def painel(rgb, texto, largura):
    """Quadro grande é reduzido; recorte pequeno cresce por fator inteiro, sem suavizar o pixel."""
    imagem = para_pil(rgb)
    if imagem.width > largura:
        imagem = reduzir(imagem, largura)
    else:
        fator = min(largura // imagem.width, largura // imagem.height)
        if fator > 1:
            imagem = imagem.resize((imagem.width * fator, imagem.height * fator), Image.NEAREST)
    return com_titulo(imagem, texto)


def quadro_marcado(rgb, caixa, largura):
    """O quadro inteiro com a caixa da --regiao desenhada: confere se ela está em cima da figura."""
    imagem = reduzir(para_pil(rgb), largura)
    escala = imagem.width / float(rgb.shape[1])
    x0, y0, x1, y1 = (valor * escala for valor in caixa)
    desenho = ImageDraw.Draw(imagem)
    desenho.rectangle((x0 - 5, y0 - 5, x1 + 5, y1 + 5), outline=(0, 0, 0), width=4)
    desenho.rectangle((x0 - 4, y0 - 4, x1 + 4, y1 + 4), outline=(255, 230, 0), width=2)
    return com_titulo(imagem, "caixa no quadro (antes)")


def numero(valor, casas):
    """Com sinal, sem o "-0.0000" de um valor que arredonda para zero."""
    texto = f"{valor:+.{casas}f}"
    return texto.replace("-", "+") if float(texto) == 0.0 else texto


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--antes", required=True, help="pasta ou arquivo do build antigo")
    ap.add_argument("--depois", required=True, help="pasta ou arquivo do build novo")
    ap.add_argument("--piso", help="pasta ou arquivo com uma segunda captura do build antigo (variação natural)")
    ap.add_argument("--saida", required=True,
                    help="pasta das imagens e do relatório; não pode ser a própria pasta de --antes, --depois ou --piso")
    ap.add_argument("--regiao", help="x0,y0,x1,y1 (fração ou pixel): compara só esta caixa do quadro (figura pequena)")
    ap.add_argument("--filtro", help="só nomes que contenham este texto")
    ap.add_argument("--limiar", type=float, default=0.06, help="diferença (0 a 1) que conta como pixel mudado")
    ap.add_argument("--largura", type=int, default=800, help="largura de cada painel na imagem lado a lado")
    args = ap.parse_args()

    if not 0.0 <= args.limiar < 1.0:
        raise ErroDeUso("--limiar pede um número de 0 a 1 (0.06 é o padrão)")
    if args.largura < 8:
        raise ErroDeUso("--largura pede pelo menos 8 pixels")
    for campo in ("antes", "depois", "piso", "saida"):
        setattr(args, campo, da_raiz(getattr(args, campo)))
    for campo in ("antes", "depois", "piso"):
        caminho = getattr(args, campo)
        if not caminho:
            continue
        if not os.path.exists(caminho) and not any(c in caminho for c in "*?["):
            raise ErroDeUso(f"não achei --{campo}: {mostrar(caminho)}")
        if os.path.isdir(caminho) and mesma_pasta(caminho, args.saida):
            raise ErroDeUso(f"--saida é a própria pasta de --{campo}: as imagens do relatório se misturariam "
                            "às capturas. Use uma pasta ao lado.")
    if os.path.isfile(args.saida):
        raise ErroDeUso(f"--saida pede uma pasta e {mostrar(args.saida)} é um arquivo")

    de_fora, soltos = [], []
    if os.path.isfile(args.antes) and os.path.isfile(args.depois):
        pares = [(os.path.splitext(os.path.basename(args.depois))[0], args.antes, args.depois)]
        nomes = [pares[0][0]]
    else:
        lista_a, lista_b = listar(args.antes, args.saida, de_fora), listar(args.depois, args.saida, de_fora)
        if args.filtro:
            lista_a = {chave: caminho for chave, caminho in lista_a.items() if args.filtro.lower() in chave}
            lista_b = {chave: caminho for chave, caminho in lista_b.items() if args.filtro.lower() in chave}
        pares, resto_a, resto_b = casar(lista_a, lista_b)
        if os.path.isfile(args.antes):  # um arquivo contra uma pasta: o resto da pasta não é falta de par
            resto_b = {}
        if os.path.isfile(args.depois):
            resto_a = {}
        soltos = sorted([f"{chave} só existe em antes" for chave in resto_a]
                        + [f"{chave} só existe em depois" for chave in resto_b], key=ordem_natural)
        if not pares:
            def amostra(lista):
                return f"{len(lista)} imagens" + (f" (ex.: {sorted(lista)[0].rsplit('/', 1)[-1]})" if lista else "")
            raise ErroDeUso(f"nenhum par de mesmo nome: antes tem {amostra(lista_a)}, depois tem {amostra(lista_b)}"
                            + (f", com o filtro '{args.filtro}'" if args.filtro else "")
                            + ". O par casa pelo nome do arquivo sem a extensão: as duas rodadas precisam do "
                              "mesmo nome de captura e do mesmo --herois.")
        nomes = [chave.rsplit("/", 1)[-1] for chave, _, _ in pares]
        if len(set(nomes)) != len(nomes):  # nome de arquivo repetido: a subpasta entra no nome
            nomes = [chave.replace("/", "__") for chave, _, _ in pares]

    piso_de = {}
    if args.piso:
        if os.path.isfile(args.piso) and len(pares) == 1:
            piso_de[pares[0][1]] = args.piso  # um par e um arquivo de piso: mede direto, sem olhar o nome
        else:
            chaves_a = {chave: caminho_a for chave, caminho_a, _ in pares}
            lista_p = listar(args.piso, args.saida, de_fora)
            for _, caminho_a, caminho_p in casar(chaves_a, lista_p)[0]:
                piso_de[caminho_a] = caminho_p
            if not piso_de:
                exemplo = f" (ex.: {sorted(lista_p)[0].rsplit('/', 1)[-1]} contra {nomes[0]})" if lista_p else ""
                print(f"aviso: --piso não tem nenhuma captura com o nome de um par{exemplo}; o veredito sai sem piso. "
                      "O piso precisa do mesmo nome de captura e do mesmo --herois do antes.", file=sys.stderr)
    for pasta in sorted(set(de_fora)):
        print(f"aviso: {mostrar(pasta)} ficou de fora (saída do comparar.py, não captura)", file=sys.stderr)
    # Tudo o que pode falhar por entrada errada falha aqui, antes de gravar: arquivo que não é
    # imagem e região torta não deixam pasta vazia nem meia dúzia de -lado.jpg sem relatório.
    for indice, (_, caminho_a, caminho_b) in enumerate(pares):
        for caminho in (caminho_a, caminho_b, piso_de.get(caminho_a)):
            if not caminho:
                continue
            try:
                with Image.open(caminho) as imagem:
                    tamanho = imagem.size
            except UnidentifiedImageError:
                raise ErroDeUso(f"não consegui abrir como imagem: {mostrar(caminho)}")
            if args.regiao and caminho == caminho_a:
                try:
                    ler_regiao(args.regiao, *tamanho)
                except ErroDeUso as falha:
                    raise ErroDeUso(f"{nomes[indice]}: {falha}")

    linhas, dados, sem_piso, caixas = [], [], [], set()
    for nome, (_, caminho_a, caminho_b) in zip(nomes, pares):
        antes, depois = abrir(caminho_a), abrir(caminho_b)
        avisos = []
        if antes.shape != depois.shape:
            avisos.append(f"tamanhos diferentes ({antes.shape[1]}x{antes.shape[0]} e {depois.shape[1]}x{depois.shape[0]}); "
                          "depois foi redimensionado")
            depois = np.asarray(para_pil(depois).resize((antes.shape[1], antes.shape[0]), Image.LANCZOS),
                                dtype=np.float32) / 255.0
        extensoes = {os.path.splitext(caminho)[1].lower() for caminho in (caminho_a, caminho_b)}
        if len(extensoes) > 1 and extensoes != {".jpg", ".jpeg"}:
            avisos.append("um lado é .jpg e o outro .png: a compressão entra na diferença")
        inteiro = antes
        altura_q, largura_q = antes.shape[:2]
        x0 = y0 = 0
        regiao = None
        if args.regiao:
            try:
                _, regiao = ler_regiao(args.regiao, largura_q, altura_q)
            except ErroDeUso as falha:
                raise ErroDeUso(f"{nome}: {falha}")
            x0, y0, x1, y1 = regiao
            antes, depois = antes[y0:y1, x0:x1], depois[y0:y1, x0:x1]
            caixas.add((largura_q, altura_q) + tuple(regiao))

        piso = None
        caminho_p = piso_de.get(caminho_a)
        if caminho_p:
            outra = abrir(caminho_p)
            if outra.shape != inteiro.shape:
                print(f"aviso: o piso de {nome} tem outro tamanho ({outra.shape[1]}x{outra.shape[0]}, e o antes "
                      f"{largura_q}x{altura_q}); este par ficou sem piso", file=sys.stderr)
            else:
                if regiao:
                    outra = outra[y0:y1, x0:x1]
                piso = medir(antes, outra, args.limiar)[0]
                piso["arquivo"] = caminho_p
                if piso["caixa"]:  # como a do par: vale no quadro inteiro, não no recorte
                    piso["caixa"] = [piso["caixa"][0] + x0, piso["caixa"][1] + y0,
                                     piso["caixa"][2] + x0, piso["caixa"][3] + y0]
        if args.piso and not piso:
            sem_piso.append(nome)

        medida, por_pixel = medir(antes, depois, args.limiar)
        veredito, passou, limites = julgar(medida, piso)
        if veredito == IGUAL:
            texto = "IGUAL (a mudança entrou no build? esta câmera mostra o que mudou?)"
        elif veredito == MUDOU:
            texto = f"mudou (por {', '.join(ROTULO[chave] for chave in passou)})"
        else:
            texto = veredito
        aviso = "; ".join(avisos)

        calor = sobrepor_calor(antes, np.clip(por_pixel * 4.0, 0.0, 1.0))
        paineis = [painel(antes, "antes", args.largura), painel(depois, "depois", args.largura),
                   painel(calor, "diferença x4", args.largura)]
        if regiao:
            paineis.append(quadro_marcado(inteiro, regiao, args.largura))
        salvar(lado_a_lado(paineis), os.path.join(args.saida, f"{nome}-lado.jpg"), 88)

        caixa = medida["caixa"]
        if caixa:
            cx0, cy0, cx1, cy1 = caixa
            altura, largura = por_pixel.shape
            area = (cx1 - cx0) * (cy1 - cy0) / float(largura * altura)
            if 0.0005 < area < 0.45:
                margem = 24
                cx0, cy0 = max(0, cx0 - margem), max(0, cy0 - margem)
                cx1, cy1 = min(largura, cx1 + margem), min(altura, cy1 + margem)
                fator = max(1, min(4, 900 // max(1, cx1 - cx0)))
                def zoom(rgb, rotulo):
                    recorte = para_pil(rgb[cy0:cy1, cx0:cx1])
                    recorte = recorte.resize((recorte.width * fator, recorte.height * fator), Image.NEAREST)
                    return com_titulo(recorte, rotulo)
                salvar(lado_a_lado([zoom(antes, "antes"), zoom(depois, "depois")]),
                       os.path.join(args.saida, f"{nome}-zoom.jpg"), 90)
                medida["zoom"] = f"{nome}-zoom.jpg"
            # no relatório a caixa do que mudou vale no quadro inteiro, não no recorte
            medida["caixa"] = [caixa[0] + x0, caixa[1] + y0, caixa[2] + x0, caixa[3] + y0]

        medida.update({"nome": nome, "antes": caminho_a, "depois": caminho_b, "veredito": veredito,
                       "passou": [ROTULO[chave] for chave in passou], "limites": limites, "aviso": aviso,
                       "regiao": list(regiao) if regiao else None, "quadro": [largura_q, altura_q], "piso": piso})
        dados.append(medida)

        piso_dif = f"{piso['dif_pct']:.3f}" if piso else "-"
        piso_mudou = f"{piso['mudou_pct']:.3f}" if piso else "-"
        linhas.append(f"| {nome} | {medida['dif_pct']:.3f} | {medida['mudou_pct']:.3f} | {piso_dif} | {piso_mudou} | "
                      f"{medida['ssim']:.3f} | {numero(medida['d_luz'], 4)} | {numero(medida['d_sat'], 4)} | "
                      f"{', '.join(medida['onde']) or '-'} | {texto}{' · ' + aviso if aviso else ''} |")

    if sem_piso and piso_de:
        print(f"aviso: {len(sem_piso)} de {len(pares)} pares ficaram sem piso: {', '.join(sem_piso)}", file=sys.stderr)

    topo = []
    if args.regiao:
        if len(caixas) == 1:
            largura_q, altura_q, x0, y0, x1, y1 = next(iter(caixas))
            topo.append(f"Região {args.regiao}: {x1 - x0} x {y1 - y0} px (x {x0} a {x1}, y {y0} a {y1}) "
                        f"de {largura_q} x {altura_q}. As medidas valem só para esta caixa.")
        else:
            topo.append(f"Região {args.regiao}: os quadros têm tamanhos diferentes; a caixa de cada par está em "
                        "relatorio.json. As medidas valem só para a caixa.")
    if args.piso and not piso_de:
        topo.append("Piso: nenhuma captura de --piso tem o nome de um par; o veredito saiu SEM piso.")
    elif sem_piso:
        topo.append(f"Piso: {len(sem_piso)} de {len(pares)} pares sem piso ({', '.join(sem_piso)}).")
    cabecalho = ("| captura | dif% | mudou% | piso dif% | piso mudou% | ssim | d_luz | d_sat | onde | veredito |\n"
                 "|---|---|---|---|---|---|---|---|---|---|")
    relatorio = "\n".join(topo + [""] * bool(topo) + [cabecalho] + linhas)
    if soltos:
        relatorio += "\n\nSem par:\n" + "\n".join(f"- {s}" for s in soltos)
    notas = []
    if not args.regiao and any(d["veredito"] != MUDOU for d in dados):
        notas.append("No quadro inteiro, figura pequena (herói a 15 m ou mais, um traço) não move estas medidas: "
                     "IGUAL ou dentro da variação natural não prova que ela ficou igual. Se era ela que devia "
                     "mudar, compare só a caixa com --regiao.")
    if any(d["veredito"] == MUDOU and not d["piso"] for d in dados):
        notas.append("Par sem piso: fumaça, fogo, água e aves também saem como mudou. Capture o build antigo duas "
                     "vezes e passe a segunda em --piso.")
    if notas:
        relatorio += "\n\n" + "\n".join(f"Nota: {nota}" for nota in notas)
    os.makedirs(args.saida, exist_ok=True)
    with open(os.path.join(args.saida, "relatorio.md"), "w", encoding="utf-8") as arquivo:
        arquivo.write(relatorio + "\n")
    with open(os.path.join(args.saida, "relatorio.json"), "w", encoding="utf-8") as arquivo:
        json.dump(dados, arquivo, ensure_ascii=False, indent=1)
    print(relatorio)
    print(f"\nimagens e relatório em {mostrar(args.saida)}")
    return 0


if __name__ == "__main__":
    sys.exit(rodar(main))

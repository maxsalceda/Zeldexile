"""Funções comuns às ferramentas de autocrítica visual do Exzel.

Só dependem de Pillow e numpy, que já estão na máquina de build.
Todas as imagens viram float32 de 0 a 1, RGB, no formato [altura, largura, 3].

Caminhos: dentro do repositório, todo caminho relativo parte da raiz do repositório
(`da_raiz`); `expandir`, `salvar`, `arquivo_de_saida` e `gravar_json` já passam por ela.
Erro de quem chamou é `ErroDeUso`: o programa que roda por `rodar(main)` sai com uma linha
em stderr e código 2, sem pilha.
"""
import colorsys
import glob
import json
import os
import re
import sys
from collections import Counter

import numpy as np
from PIL import Image, ImageDraw, ImageFont, UnidentifiedImageError

EXTENSOES = (".png", ".jpg", ".jpeg")
SKILL = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
RAIZ = os.path.abspath(os.path.join(SKILL, "..", "..", ".."))

# Imagens que os programas da skill gravam e que não são quadro do jogo: o mapa do -zxestavel,
# o lado a lado e o zoom do comparar.py, o mapa do cintilacao.py, o traço marcado do contorno.py,
# as faixas do paleta.py, a folha de estalos do estabilidade.py e as folhas do folha.py.
NAO_QUADRO_FIM = ("-mapa", "-lado", "-zoom", "-pisca", "-marcado", "-paleta", "-estalos")
NAO_QUADRO_INICIO = ("folha-",)


class ErroDeUso(ValueError):
    """Erro de quem chamou: arquivo que não existe, pasta no lugar de arquivo, região torta."""


def da_raiz(caminho):
    """Caminho relativo vale a partir da raiz do repositório.

    Dentro do repositório (na raiz, na pasta da skill, em Builds/...) todo caminho
    relativo parte da raiz, para que `Builds/vis/x` caia sempre no mesmo lugar, não
    importa de onde o programa foi chamado. Fora do repositório (pasta de rascunho)
    vale a pasta atual, como em qualquer programa.
    """
    if not caminho or os.path.isabs(caminho):
        return caminho
    aqui = os.path.normcase(os.path.abspath(os.getcwd()))
    raiz = os.path.normcase(RAIZ)
    if aqui == raiz or aqui.startswith(raiz + os.sep):
        return os.path.normpath(os.path.join(RAIZ, caminho))
    return os.path.abspath(caminho)


def mostrar(caminho):
    """Caminho para mensagem: a partir da raiz quando está no repositório, sempre com barra normal."""
    absoluto = os.path.abspath(da_raiz(caminho))
    try:
        relativo = os.path.relpath(absoluto, RAIZ)
    except ValueError:  # outro disco
        relativo = ".."
    return (absoluto if relativo.startswith("..") else relativo).replace(os.sep, "/")


def console_utf8():
    """Evita erro de acento quando a saída vai para arquivo ou cano no Windows."""
    for fluxo in (sys.stdout, sys.stderr):
        try:
            fluxo.reconfigure(encoding="utf-8")
        except Exception:
            pass


def rodar(principal):
    """Roda o `main` de um programa. Erro de uso vira uma linha em stderr e código 2, sem pilha."""
    console_utf8()
    try:
        return principal()
    except ErroDeUso as erro:
        mensagem = str(erro)
    except UnidentifiedImageError as erro:
        mensagem = f"não consegui abrir como imagem ({erro})"
    except FileNotFoundError as erro:
        mensagem = f"não achei {erro.filename or erro}"
    except (PermissionError, IsADirectoryError) as erro:
        alvo = erro.filename
        if alvo and os.path.isdir(alvo):
            mensagem = f"{alvo} é uma pasta e aqui vai um arquivo"
        else:
            mensagem = f"sem permissão para ler ou gravar {alvo or erro}"
    except OSError as erro:
        mensagem = str(erro)
    except MemoryError:
        mensagem = "faltou memória: passe menos imagens de cada vez"
    print("erro: " + " ".join(mensagem.split()), file=sys.stderr)
    return 2


def ordem_natural(texto):
    return [int(t) if t.isdigit() else t.lower() for t in re.split(r"(\d+)", texto)]


def conferir_entradas(entradas):
    """Antes de `expandir`: arquivo dado pelo nome que não existe é erro de uso, não aviso.

    Curinga ou pasta sem imagem nenhuma só avisa: pode haver outras entradas com imagem.
    """
    for entrada in entradas:
        caminho = da_raiz(entrada)
        if any(c in caminho for c in "*?["):
            if not any(p.lower().endswith(EXTENSOES) for p in glob.glob(caminho)):
                print(f"aviso: {entrada} não casou com nenhuma imagem", file=sys.stderr)
        elif os.path.isdir(caminho):
            if not any(n.lower().endswith(EXTENSOES) for n in os.listdir(caminho)):
                print(f"aviso: a pasta {entrada} não tem imagem (.png, .jpg) direto nela", file=sys.stderr)
        elif not os.path.isfile(caminho):
            raise ErroDeUso(f"não achei {mostrar(caminho)}")


def expandir(entradas):
    """Aceita arquivos, pastas e curingas. Devolve a lista em ordem natural."""
    achados = []
    for entrada in entradas:
        entrada = da_raiz(entrada)
        if os.path.isdir(entrada):
            for nome in os.listdir(entrada):
                if nome.lower().endswith(EXTENSOES):
                    achados.append(os.path.join(entrada, nome))
        elif any(c in entrada for c in "*?["):
            achados.extend(p for p in glob.glob(entrada) if p.lower().endswith(EXTENSOES))
        elif os.path.isfile(entrada):
            achados.append(entrada)
        else:
            print(f"aviso: não achei {entrada}", file=sys.stderr)
    vistos, unicos = set(), []
    for caminho in achados:
        chave = os.path.normcase(os.path.abspath(caminho))
        if chave not in vistos:
            vistos.add(chave)
            unicos.append(caminho)
    return sorted(unicos, key=lambda p: ordem_natural(os.path.basename(p)))


def nao_e_quadro(caminho):
    """Verdadeiro para imagem de relatório (mapa, lado a lado, folha), pelo nome."""
    nome = os.path.splitext(os.path.basename(caminho))[0].lower()
    return nome.endswith(NAO_QUADRO_FIM) or nome.startswith(NAO_QUADRO_INICIO)


def so_quadros(caminhos, tudo=False, entradas=None):
    """Deixa de fora, avisando em stderr, o que não é quadro do jogo. Devolve (quadros, fora).

    Uma pasta inteira ou um curinga largo traz junto o mapa do -zxestavel, o lado a lado do
    comparar.py e as folhas, e a medida sai falsa sem ninguém reclamar. `tudo` desliga o filtro.
    Com `entradas` (o que veio na linha de comando), o arquivo dado pelo próprio nome fica.
    """
    if tudo:
        return list(caminhos), []
    pedidos = set()
    for entrada in entradas or []:
        caminho = da_raiz(entrada)
        if os.path.isfile(caminho):
            pedidos.add(os.path.normcase(os.path.abspath(caminho)))
    fora = [c for c in caminhos
            if nao_e_quadro(c) and os.path.normcase(os.path.abspath(c)) not in pedidos]
    if fora:
        nomes = ", ".join(os.path.basename(c) for c in fora[:3]) + (", ..." if len(fora) > 3 else "")
        print(f"aviso: {len(fora)} arquivo(s) que não são quadro ficaram de fora ({nomes}); --tudo inclui",
              file=sys.stderr)
    return [c for c in caminhos if c not in fora], fora


def ler_trecho(texto):
    """"79-166" vira (79, 166): os números de quadro, como estão no nome do arquivo."""
    achado = re.fullmatch(r"\s*(\d+)\s*-\s*(\d+)\s*", texto or "")
    if not achado:
        raise ErroDeUso(f"--trecho pede INICIO-FIM com o número dos quadros (por exemplo 79-166); veio {texto!r}")
    inicio, fim = int(achado.group(1)), int(achado.group(2))
    return min(inicio, fim), max(inicio, fim)


def no_trecho(caminhos, trecho):
    """Só os quadros cujo último número do nome fica entre os dois do trecho, com eles."""
    inicio, fim = trecho
    dentro = []
    for caminho in caminhos:
        numeros = re.findall(r"\d+", os.path.splitext(os.path.basename(caminho))[0])
        if numeros and inicio <= int(numeros[-1]) <= fim:
            dentro.append(caminho)
    return dentro


def pulo_na_numeracao(caminhos):
    """Os dois primeiros nomes entre os quais a numeração muda de passo, ou None se ela é regular.

    Quadros seguidos saem numerados de 1 em 1 (ou sempre com o mesmo passo). As amostras do
    -zxestavel (000, 001, 015, 016, ...) mudam de passo: são pares, não uma sequência.
    """
    numeros = []
    for caminho in caminhos:
        achados = re.findall(r"\d+", os.path.splitext(os.path.basename(caminho))[0])
        if not achados:
            return None
        numeros.append(int(achados[-1]))
    for i in range(2, len(numeros)):
        if numeros[i] - numeros[i - 1] != numeros[1] - numeros[0]:
            return os.path.basename(caminhos[i - 1]), os.path.basename(caminhos[i])
    return None


def rotulos(caminhos):
    """Um rótulo por imagem: o nome sem extensão; se repetir, com a pasta pai (antes/x, depois/x).

    Pasta que é igual em todos os repetidos não entra no rótulo: `antes/traco-kaya/x.png` e
    `depois/traco-kaya/x.png` (o arranjo da bateria) viram "antes/x" e "depois/x".
    """
    partes = [os.path.abspath(c).replace("\\", "/").split("/") for c in caminhos]
    nomes = [os.path.splitext(p[-1])[0] for p in partes]
    # mesmo nome na mesma pasta só difere pela extensão: o rótulo leva a extensão
    pastas = Counter(("/".join(p[:-1]).lower(), n.lower()) for p, n in zip(partes, nomes))
    for i, p in enumerate(partes):
        if pastas[("/".join(p[:-1]).lower(), nomes[i].lower())] > 1:
            nomes[i] = p[-1]
    pais = [[] for _ in nomes]   # as pastas que entram no rótulo, da mais alta para a mais baixa
    nivel = [0] * len(nomes)     # quantas pastas acima do arquivo já foram olhadas
    while True:
        saida = ["/".join(pais[i] + [nomes[i]]) for i in range(len(nomes))]
        grupos = {}
        for i, rotulo in enumerate(saida):
            grupos.setdefault(rotulo.lower(), []).append(i)
        subiu = False
        for grupo in grupos.values():
            # sobe uma pasta em cada repetido, sem chegar à letra do disco
            sobem = [i for i in grupo if len(grupo) > 1 and nivel[i] + 2 <= len(partes[i]) - 1]
            for i in sobem:
                nivel[i] += 1
            vistas = {partes[i][-1 - nivel[i]].lower() for i in sobem}
            if len(vistas) > 1 or (sobem and len(sobem) < len(grupo)):  # a pasta separa alguém do grupo
                for i in sobem:
                    pais[i].insert(0, partes[i][-1 - nivel[i]])
            subiu = subiu or bool(sobem)
        if not subiu:
            return saida


def nome_de_arquivo(rotulo):
    """Rótulo de `rotulos` virado em nome de arquivo (a barra da pasta pai vira "-")."""
    return re.sub(r"[^\w.-]+", "-", rotulo).strip("-")


def abrir(caminho):
    with Image.open(caminho) as imagem:
        return np.asarray(imagem.convert("RGB"), dtype=np.float32) / 255.0


def para_pil(rgb):
    return Image.fromarray((np.clip(rgb, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8))


def salvar(rgb_ou_pil, caminho, qualidade=90):
    imagem = rgb_ou_pil if isinstance(rgb_ou_pil, Image.Image) else para_pil(rgb_ou_pil)
    caminho = da_raiz(caminho)
    pasta = os.path.dirname(os.path.abspath(caminho))
    os.makedirs(pasta, exist_ok=True)
    if caminho.lower().endswith((".jpg", ".jpeg")):
        imagem.convert("RGB").save(caminho, quality=qualidade)
    else:
        imagem.save(caminho)


def arquivo_de_saida(caminho, opcao, imagem=False):
    """Confere, antes de calcular, que `--saida` ou `--json` aponta para um arquivo. Devolve pela raiz."""
    caminho = da_raiz(caminho)
    if os.path.isdir(caminho):
        raise ErroDeUso(f"{opcao} pede um arquivo e {mostrar(caminho)} é uma pasta")
    if imagem and not caminho.lower().endswith(EXTENSOES):
        raise ErroDeUso(f"{opcao} pede um arquivo .jpg ou .png; veio {mostrar(caminho)}")
    return caminho


def imagens_da_chamada(entradas, tudo=False):
    """As imagens de uma chamada que mede uma por uma (contorno.py, paleta.py), já conferidas.

    Imagem de relatório que veio de pasta ou curinga fica de fora, avisando; dada pelo nome, entra.
    """
    conferir_entradas(entradas)
    caminhos, fora = so_quadros(expandir(entradas), tudo, entradas)
    if not caminhos:
        raise ErroDeUso("nenhuma imagem encontrada" + (f" ({len(fora)} de relatório ficaram de fora; --tudo inclui)"
                                                         if fora else ""))
    return caminhos


def saidas_por_imagem(saida, caminhos, sufixo):
    """Onde gravar a imagem de cada entrada de um programa que mede várias imagens.

    `--saida` terminada em .jpg ou .png é um arquivo e só vale com uma imagem. Qualquer outro
    nome é uma pasta: sai `<nome da imagem><sufixo>.jpg` para cada uma, e o nome leva a pasta
    pai quando duas imagens têm o mesmo nome.
    """
    if not saida:
        return [None] * len(caminhos)
    destino = da_raiz(saida)
    if destino.lower().endswith(EXTENSOES) and not os.path.isdir(destino):
        if len(caminhos) > 1:
            raise ErroDeUso(f"com {len(caminhos)} imagens, --saida é uma pasta (sai um <nome>{sufixo}.jpg "
                            f"por imagem); veio o arquivo {mostrar(destino)}")
        return [destino]
    if os.path.isfile(destino):
        raise ErroDeUso(f"--saida pede uma pasta ou um arquivo .jpg ou .png; {mostrar(destino)} é outro arquivo")
    return [os.path.join(destino, nome_de_arquivo(rotulo) + sufixo + ".jpg") for rotulo in rotulos(caminhos)]


def gravar_json(dados, caminho):
    """Grava os números em JSON (UTF-8), criando a pasta que faltar. Devolve o caminho pela raiz."""
    caminho = arquivo_de_saida(caminho, "--json")
    os.makedirs(os.path.dirname(os.path.abspath(caminho)), exist_ok=True)
    with open(caminho, "w", encoding="utf-8") as arquivo:
        json.dump(dados, arquivo, ensure_ascii=False, indent=1)
    return caminho


def luminancia(rgb):
    """Luma Rec. 709 sobre o valor já codificado (o que o olho vê na captura)."""
    return rgb[..., 0] * 0.2126 + rgb[..., 1] * 0.7152 + rgb[..., 2] * 0.0722


def saturacao_valor(rgb):
    maximo = rgb.max(axis=-1)
    minimo = rgb.min(axis=-1)
    saturacao = np.where(maximo > 1e-6, (maximo - minimo) / np.maximum(maximo, 1e-6), 0.0)
    return saturacao, maximo


def matiz_graus(cor):
    """Matiz (0 a 360) de uma cor RGB de 0 a 1. Sem sentido se a cor for quase cinza."""
    h, _, _ = colorsys.rgb_to_hsv(float(cor[0]), float(cor[1]), float(cor[2]))
    return h * 360.0


def distancia_matiz(a, b):
    d = abs(a - b) % 360.0
    return min(d, 360.0 - d)


def em_hex(cor):
    r, g, b = (int(round(float(c) * 255.0)) for c in np.clip(cor, 0.0, 1.0))
    return f"#{r:02x}{g:02x}{b:02x}"


def ler_regiao(texto, largura, altura):
    """"nome=x0,y0,x1,y1" ou "x0,y0,x1,y1". Valores até 1 são frações do quadro.

    Fração serve para a mesma região valer em capturas de tamanhos diferentes.
    """
    nome, inteiro = None, texto
    if "=" in texto:
        nome, texto = texto.split("=", 1)
    try:
        partes = [float(p) for p in texto.replace(";", ",").split(",")]
    except ValueError:
        partes = []
    if len(partes) != 4 or not all(np.isfinite(partes)):
        raise ErroDeUso(f"região pede 4 números, x0,y0,x1,y1 ou nome=x0,y0,x1,y1; veio {inteiro!r}")
    if max(partes) <= 1.0:
        partes = [partes[0] * largura, partes[1] * altura, partes[2] * largura, partes[3] * altura]
    x0, y0, x1, y1 = (int(round(p)) for p in partes)
    x0, x1 = sorted((max(0, min(largura, x0)), max(0, min(largura, x1))))
    y0, y1 = sorted((max(0, min(altura, y0)), max(0, min(altura, y1))))
    if x1 - x0 < 2 or y1 - y0 < 2:
        raise ErroDeUso(f"região vazia num quadro de {largura}x{altura}: {inteiro!r}")
    return nome or f"{x0},{y0},{x1},{y1}", (x0, y0, x1, y1)


def media_em_caixa(valores, lado):
    """Média numa janela quadrada de `lado` pixels, com imagem integral (borda espelhada).

    A soma corre em float64: em float32 a imagem integral de um quadro de 1600x900 passa de
    400 mil e perde casas, e a média ficava dependente do tamanho da imagem.
    """
    raio = lado // 2
    estendido = np.pad(valores.astype(np.float64), raio, mode="reflect")
    integral = np.cumsum(np.cumsum(estendido, axis=0), axis=1)
    integral = np.pad(integral, ((1, 0), (1, 0)))
    h, w = valores.shape
    soma = (integral[lado:lado + h, lado:lado + w] - integral[:h, lado:lado + w]
            - integral[lado:lado + h, :w] + integral[:h, :w])
    return (soma / float(lado * lado)).astype(np.float32)


def mapa_de_calor(valor):
    """0 = transparente (preto), 0,5 = laranja, 1 = branco amarelado."""
    v = np.clip(valor, 0.0, 1.0)
    r = np.clip(v * 2.2, 0.0, 1.0)
    g = np.clip(v * 2.2 - 0.7, 0.0, 1.0)
    b = np.clip(v * 3.0 - 2.2, 0.0, 1.0)
    return np.stack([r, g, b], axis=-1)


def sobrepor_calor(rgb, valor, forca=0.85):
    """Quadro em cinza escurecido com o calor por cima: mostra ONDE olhar."""
    cinza = luminancia(rgb)[..., None] * 0.45
    base = np.repeat(cinza, 3, axis=-1)
    peso = np.clip(valor, 0.0, 1.0)[..., None] * forca
    return base * (1.0 - peso) + mapa_de_calor(valor) * peso


def fonte(tamanho=16):
    for nome in ("segoeui.ttf", "arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(nome, tamanho)
        except Exception:
            continue
    return ImageFont.load_default()


def rotular(imagem, texto, tamanho=16):
    """Escreve um rótulo com fundo no canto de cima; devolve a mesma imagem PIL."""
    desenho = ImageDraw.Draw(imagem)
    letra = fonte(tamanho)
    caixa = desenho.textbbox((0, 0), texto, font=letra)
    desenho.rectangle((0, 0, caixa[2] + 10, caixa[3] + 8), fill=(0, 0, 0))
    desenho.text((5, 3), texto, fill=(255, 255, 255), font=letra)
    return imagem


def reduzir(imagem, largura):
    if imagem.width <= largura:
        return imagem
    altura = max(1, round(imagem.height * largura / imagem.width))
    return imagem.resize((largura, altura), Image.LANCZOS)


def lado_a_lado(imagens, espaco=6, fundo=(18, 18, 18)):
    altura = max(i.height for i in imagens)
    largura = sum(i.width for i in imagens) + espaco * (len(imagens) - 1)
    tela = Image.new("RGB", (largura, altura), fundo)
    x = 0
    for imagem in imagens:
        tela.paste(imagem, (x, 0))
        x += imagem.width + espaco
    return tela


def celula_da_grade(x, y, largura, altura):
    """Nome da célula numa grade 3 x 3, para dizer em palavras onde algo aconteceu."""
    colunas = ("esquerda", "centro", "direita")
    linhas = ("alto", "meio", "baixo")
    c = min(2, int(3 * x / max(1, largura)))
    l = min(2, int(3 * y / max(1, altura)))
    return f"{linhas[l]}-{colunas[c]}"

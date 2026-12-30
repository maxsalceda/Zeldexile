"""Custo: recolhe as medidas de custo que o jogo e a bateria escrevem e compara antes e depois.

O jogo mede o tempo do quadro em várias capturas, mas cada uma escreve numa linha diferente
do log, e o -zxbench escreve em CSV. Este programa junta tudo numa tabela só, diz de que tipo
é cada número e, com duas rodadas, diz o que ficou mais caro ou mais barato além do ruído.

Exemplos (da raiz do repositório):
  python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py Builds/vis/<assunto>/depois
  python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2
  python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --piso Builds/vis/<assunto>/antes-3 --json Builds/vis/<assunto>/custo.json

Caminho relativo parte da raiz do repositório, de onde quer que o programa seja chamado (fora
do repositório, da pasta atual). As medidas casam pelo nome: use os mesmos nomes de captura no
antes, no depois e nos pisos.

O que ele lê, em qualquer pasta ou arquivo passado (procura também nas subpastas):
  *.log, log*.txt   "Custo <nome>: X ms (95%: Y)", da ordem medir do -zxponto;
                    "... quadro mediano X ms, p95 Y ms", do -zxvale, do -zxqueda e do -zxlago;
                    "Moradores: custo do quadro ..., com X ms, sem Y ms", do -zxmoradores -zxparte
                    custo (duas medidas, sem p95);
                    "Cabelo <nome>: ... custo X ms.", do -zxcabelo: média por quadro só da simulação
                    do cabelo, no processador;
                    "ZXINK tempo jogo: heroi com contorno X ms (min Y), sem contorno ..." e a linha
                    "cheio: ..." que vem logo abaixo, do -zxink: tempo por desenho do herói sozinho
                    num alvo fora da tela (o tamanho vem na linha), mediana de 9 rodadas e a menor
                    delas (o -zxink não roda com Kaya nem Anahí: essa linha só existe em log antigo);
                    "Vale 4s: ..." do -zxfield, medido com VSync ligado e preso à taxa do monitor:
                    aparece marcado e fica fora da comparação
  bench.csv         -zxbench: uma linha por mirante e a do sobrevoo, com os lotes e as instâncias
                    da natureza. A coluna media_ms é MÉDIA, não mediana: tipo "bench (média)"
  custo.csv         -zxbench -zxcusto: ms de processador da thread principal, sem a espera pela
                    placa, com grupos ligados e desligados. Aqui media_ms é mediana: tipo
                    "custo.csv (mediana, só processador)". O jogo grava o nome com ";" dentro
                    (mirante;grupo;rodada); sai como "mirante / grupo / rodada". Cada "todos" ou
                    "tudo" é a medida de tudo ligado feita logo antes de um grupo desligado, e sai
                    com o nome dele: "entrada / tudo (vizinho de sem Aves do vale) / 1"
  bench.txt         a linha "Memória: alocada ... MB, reservada ... MB" (memória do processador)
  bateria.json      memória de vídeo amostrada por bateria.py --gpu: o pico e, quando o arquivo
                    traz, o patamar. A mediana dos arquivos antigos não entra: numa captura curta
                    ela cai na subida da carga e muda sozinha

Como ler: nas linhas de log e no bench.csv o número é o tempo de parede do quadro inteiro
(processador + placa + apresentação), na resolução da janela. NÃO é tempo de placa. Não misture
tipos: a média do bench não se compara com a mediana do medir, nem o custo.csv (só processador)
com o tempo de parede. Só vale comparar duas rodadas feitas uma logo depois da outra, na mesma
máquina, com a mesma janela e uma janela do jogo por vez.

Ruído: --piso é outra medida do MESMO executável do antes, feita na mesma sessão; pode vir mais
de uma vez. O ruído de cada medida é a maior diferença entre o antes e os pisos, nunca menos de
6% (no p95, o dobro). Sem --piso, e em medida que nenhum piso tem, o ruído é SUPOSTO em 25,6%: o
pior medido em 23/12/2026 nesta máquina no mesmo executável (de 3,95 para 4,96 ms na mesma vista,
cada medida com outra janela do jogo aberta). A conta é sempre sobre o antes, e os 25,6% são
esse par contado sobre o menor, para cobrir os dois sentidos (do maior para o menor são 20,4%).
É uma régua, não um teto: só o --piso diz o ruído do dia, e um piso só é uma amostra só. O
programa diz quando supôs. --ruido troca o mínimo (com --piso) ou o valor suposto (sem).

Vereditos: tempo sai "igual (dentro do ruído de N%)", "MAIS CARO", "mais barato" ou, com o
primeiro número igual, "PIORES QUADROS MAIS LENTOS" ou "piores quadros mais rápidos"; quando o
ruído foi suposto, a palavra "suposto" vem junto ("igual (dentro do ruído suposto de 25.6%)").
Memória de vídeo se compara pelo pico, em MB: mais de 50 MB para cima é "MAIS MEMÓRIA", para
baixo "menos memória", senão "igual". Memória do processador não tem critério: sai só a diferença.

Código de saída: 0 = leu (e comparou: leia os vereditos); 1 = nenhuma medida com o mesmo nome
nas duas rodadas; 2 = erro de uso (caminho que não existe, opção errada), com uma linha em stderr.
"""
import argparse
import json
import os
import re
import sys

from _comum import console_utf8, da_raiz

RUIDO_MINIMO = 6.0     # % com --piso
RUIDO_SUPOSTO = 25.6   # % sem --piso: de 3,95 para 4,96 ms no mesmo executável e na mesma vista em 23/12/2026,
                       # contado sobre o menor (25,57%), para cobrir os dois sentidos
LIMITE_VRAM_MB = 50.0  # rubrica, C8

# tipo: (como sai na tabela, unidade, o que é o primeiro número, o que é o segundo)
TIPOS = {
    "medir": ("medir (mediana)", "ms", "mediana", "p95"),
    "vale": ("-zxvale (mediana)", "ms", "mediana", "p95"),
    "queda": ("-zxqueda (mediana)", "ms", "mediana", "p95"),
    "lago": ("-zxlago (mediana)", "ms", "mediana", "p95"),
    "log": ("log (mediana)", "ms", "mediana", "p95"),
    "vsync": ("-zxfield (mediana, VSync ligado)", "ms", "mediana", "p95"),
    "moradores": ("-zxmoradores (mediana)", "ms", "mediana", None),
    "cabelo": ("-zxcabelo (média, só a simulação)", "ms", "média", None),
    "tinta": ("-zxink (mediana de 9, por desenho)", "ms", "mediana", "mín"),
    "bench": ("bench (média)", "ms", "média", "p95"),
    "custo": ("custo.csv (mediana, só processador)", "ms", "mediana", "p95"),
    "memoria": ("bench.txt (memória de CPU)", "MB", "alocada", "reservada"),
    "vram": ("memória de vídeo (pico)", "MB", "pico", "patamar"),
}

NUM = r"(-?\d+(?:[.,]\d+)?)"
MEDIANA_P95 = r"quadro mediano " + NUM + r" ms, p95 " + NUM + r" ms"
PADROES = [
    ("medir", re.compile(r"Custo (?P<nome>.+?): " + NUM + r" ms \(95%: " + NUM + r"\)")),
    ("lago", re.compile(r"Lago, (?P<nome>.+?): " + MEDIANA_P95)),
    ("vale", re.compile(r"Vale: (?P<nome>.+?), " + MEDIANA_P95)),
    ("queda", re.compile(r"(?P<nome>Queda): " + MEDIANA_P95)),
    ("vsync", re.compile(r"(?P<nome>Vale 4s): [\d.,]+ FPS, mediana " + NUM + r" ms, p95 " + NUM + r" ms")),
    ("log", re.compile(r"(?P<nome>[^:]{2,60}): .*?" + MEDIANA_P95)),
]
TINTA = re.compile(r"(?P<nome>\w+): heroi com contorno " + NUM + r" ms \(min " + NUM + r"\), sem contorno "
                   + NUM + r" ms \(min " + NUM + r"\)")
CABELO = re.compile(r"Cabelo (?P<nome>.+?): balan.o .*custo " + NUM + r" ms\.")
MORADORES = re.compile(r"Moradores: custo do quadro (?P<nome>.+?), com " + NUM + r" ms, sem " + NUM + r" ms")
COLUNAS_DO_BENCH = ("quadros", "pior_ms", "fps_medio", "lotes_natureza", "instancias_natureza")


def erro(mensagem):
    """Erro de uso: uma linha em stderr e código 2, sem pilha."""
    print("erro: " + mensagem, file=sys.stderr)
    sys.exit(2)


def num(texto):
    return float(texto.replace(",", "."))


def medidas_da_linha(linha):
    """[(tipo, nome, primeiro, segundo)] de uma linha de log. Uma linha pode trazer duas medidas."""
    achado = TINTA.search(linha)
    if achado:
        vista = achado.group("nome")
        com, com_min, sem, sem_min = (num(g) for g in achado.groups()[1:])
        return [("tinta", f"herói {vista}, com contorno", com, com_min),
                ("tinta", f"herói {vista}, sem contorno", sem, sem_min)]
    achado = MORADORES.search(linha)
    if achado:
        lugar = achado.group("nome")
        return [("moradores", f"Moradores {lugar}, com moradores", num(achado.group(2)), None),
                ("moradores", f"Moradores {lugar}, sem moradores", num(achado.group(3)), None)]
    achado = CABELO.search(linha)
    if achado:
        return [("cabelo", f"Cabelo {achado.group('nome')}", num(achado.group(2)), None)]
    for tipo, padrao in PADROES:
        achado = padrao.search(linha)
        if achado:
            grupos = achado.groups()
            return [(tipo, achado.group("nome").strip(), num(grupos[-2]), num(grupos[-1]))]
    return []


def arquivos_de(entrada):
    if os.path.isfile(entrada):
        yield entrada
        return
    for pasta, subpastas, nomes in os.walk(entrada):
        subpastas.sort()
        for nome in sorted(nomes):
            baixo = nome.lower()
            if baixo.endswith((".log", ".csv")) or baixo in ("bench.txt", "bateria.json") or \
                    (baixo.startswith("log") and baixo.endswith(".txt")):
                yield os.path.join(pasta, nome)


def ler_csv(caminho, guardar):
    """bench.csv e custo.csv do -zxbench. O custo.csv traz ';' dentro do nome: sobram colunas."""
    with open(caminho, encoding="utf-8-sig", errors="replace") as arquivo:
        cab = arquivo.readline().strip().split(";")
        if "media_ms" not in cab:
            return
        linhas = [linha.strip().split(";") for linha in arquivo if linha.strip()]
    linhas = [linha for linha in linhas if len(linha) >= len(cab)]
    do_custo = os.path.basename(caminho).lower() == "custo.csv" or any(len(linha) > len(cab) for linha in linhas)
    nomes = [[parte.strip() for parte in linha[:len(linha) - len(cab) + 1]] for linha in linhas]
    for indice, partes in enumerate(nomes[:-1]):
        # O -zxcusto mede "todos" (ou "tudo") logo antes de cada grupo desligado: o vizinho leva o nome do grupo.
        seguinte = nomes[indice + 1]
        if len(partes) == 3 and len(seguinte) == 3 and partes[1] in ("todos", "tudo") \
                and seguinte[1] not in ("todos", "tudo") and (partes[0], partes[2]) == (seguinte[0], seguinte[2]):
            partes[1] = f"{partes[1]} (vizinho de {seguinte[1]})"
    for linha, partes in zip(linhas, nomes):
        nome = " / ".join(partes)
        campo = dict(zip(cab[1:], linha[len(partes):]))
        try:
            primeiro = num(campo["media_ms"])
            segundo = num(campo["p95_ms"]) if campo.get("p95_ms") else None
        except ValueError:
            continue
        extra = {}
        for coluna in COLUNAS_DO_BENCH:
            try:
                valor = num(campo.get(coluna, ""))
                extra[coluna] = int(valor) if valor == int(valor) and not coluna.endswith("_ms") else valor
            except (ValueError, OverflowError):
                pass
        guardar(caminho, nome, "custo" if do_custo else "bench", primeiro, segundo, **extra)


def ler_bateria(caminho, guardar):
    """Memória de vídeo do bateria.py --gpu. Lê o formato antigo (pico e mediana) e o novo (pico e patamar)."""
    with open(caminho, encoding="utf-8-sig") as arquivo:
        dados = json.load(arquivo)
    for captura in dados.get("capturas", []):
        gpu = captura.get("gpu") or {}
        if gpu.get("vram_pico_mb") is None:
            continue
        # A mediana de todas as amostras fica de fora: em captura curta ela cai na subida da carga.
        extra = {k: v for k, v in gpu.items() if k.startswith(("uso3d", "amostras")) and isinstance(v, (int, float))}
        if isinstance(gpu.get("amostras"), (list, tuple)):
            extra["amostras"] = len(gpu["amostras"])
        patamar = gpu.get("vram_patamar_mb")
        guardar(caminho, f"{captura.get('nome', '?')}: memória de vídeo", "vram", float(gpu["vram_pico_mb"]),
                float(patamar) if patamar is not None else None, **extra)


def ler(entrada):
    """{chave: {"valor", "segundo", "tipo", ...}} de uma pasta ou arquivo. Sai se o caminho não existe."""
    if not os.path.exists(entrada):
        erro(f"não achei {entrada}")
    medidas = {}
    base = entrada if os.path.isdir(entrada) else os.path.dirname(entrada)

    def guardar(caminho, nome, tipo, valor, segundo, **extra):
        origem = os.path.splitext(os.path.relpath(caminho, base))[0].replace("\\", "/")
        chave = f"{origem} · {nome}"
        indice = 2
        while chave in medidas:
            chave = f"{origem} · {nome} #{indice}"
            indice += 1
        medidas[chave] = {"valor": valor, "segundo": segundo, "tipo": tipo, **extra}

    for caminho in arquivos_de(entrada):
        nome_arquivo = os.path.basename(caminho).lower()
        try:
            if nome_arquivo == "bateria.json":
                ler_bateria(caminho, guardar)
            elif nome_arquivo.endswith(".csv"):
                ler_csv(caminho, guardar)
            elif nome_arquivo == "bench.txt":
                with open(caminho, encoding="utf-8-sig", errors="replace") as arquivo:
                    for linha in arquivo:
                        achado = re.search(r"alocada " + NUM + r" MB, reservada " + NUM + r" MB", linha)
                        if achado:
                            guardar(caminho, "memória de CPU", "memoria", num(achado.group(1)), num(achado.group(2)))
            else:
                with open(caminho, encoding="utf-8", errors="replace") as arquivo:
                    for linha in arquivo:
                        if " ms" not in linha:
                            continue
                        for tipo, nome, valor, segundo in medidas_da_linha(linha):
                            guardar(caminho, nome, tipo, valor, segundo)
        except Exception as falha:
            print(f"aviso: não li {caminho}: {falha}", file=sys.stderr)
    return medidas


def casas_de(medida):
    """Medida pequena (cabelo, um desenho) pede uma casa a mais; a linha inteira usa a mesma."""
    return 3 if abs(medida["valor"]) < 1 else 2


def formato(valor, unidade, casas=2, sinal=False):
    if valor is None:
        return "-"
    marca = "+" if sinal else ""
    if unidade == "MB":
        return f"{valor:{marca}.1f} MB"
    return f"{valor:{marca}.{casas}f} ms"


def pct_curto(valor):
    """Porcentagem do ruído com até uma casa, sem zero sobrando: 25.6, 6, 13.4."""
    return f"{valor:.1f}".rstrip("0").rstrip(".")


def sem_unidade(valor, unidade, casas=2):
    return formato(valor, unidade, casas).rsplit(" ", 1)[0]


def para_json(medida):
    rotulo, unidade, primeiro_e, segundo_e = TIPOS[medida["tipo"]]
    return {**medida, "tipo": rotulo, "unidade": unidade, "valor_e": primeiro_e,
            "segundo_e": segundo_e if medida["segundo"] is not None else None}


def gravar_json(caminho, dados):
    pasta = os.path.dirname(os.path.abspath(caminho))
    os.makedirs(pasta, exist_ok=True)
    with open(caminho, "w", encoding="utf-8") as arquivo:
        json.dump(dados, arquivo, ensure_ascii=False, indent=1)


def mostrar(medidas):
    if not medidas:
        print("nenhuma medida de custo encontrada. Quem mede: roteiro de -zxponto com a ordem 'medir' (dos prontos,"
              " só o de traço e o de matriz têm; os de rosto, contraluz e cor não), -zxbench, -zxvale, -zxqueda,"
              " -zxlago -zxparte custo, -zxmoradores -zxparte custo, -zxcabelo e bateria.py --gpu.")
        return
    largura = min(78, max(len(k) for k in medidas))
    largura_tipo = max(len(TIPOS[m["tipo"]][0]) for m in medidas.values())
    print(f"{'medida':<{largura}}  {'tipo':<{largura_tipo}}  {'valor':>11}  segundo número e notas")
    for chave, m in medidas.items():
        rotulo, unidade, _, segundo_e = TIPOS[m["tipo"]]
        notas = []
        casas = casas_de(m)
        if m["segundo"] is not None and segundo_e:
            notas.append(f"{segundo_e} {formato(m['segundo'], unidade, casas)}")
        if "lotes_natureza" in m:
            notas.append(f"lotes {m['lotes_natureza']}, instâncias {m.get('instancias_natureza', '-')}")
        if m["tipo"] == "vram" and "amostras_patamar" in m:
            notas.append(f"{m['amostras_patamar']} de {m.get('amostras', '?')} amostras no patamar")
        elif m["tipo"] == "vram" and "amostras" in m:
            notas.append(f"{m['amostras']} amostras")
        if m["tipo"] == "vsync":
            notas.append("VSync ligado: não compare")
        print(f"{chave:<{largura}}  {rotulo:<{largura_tipo}}  {formato(m['valor'], unidade, casas):>11}  "
              f"{' · '.join(notas)}".rstrip())


def ruido_medido(chave, antes, pisos):
    """Maior diferença, em %, entre o antes e cada piso que tem a medida: (primeiro, segundo, quantos pisos)."""
    difs, difs2 = [], []
    for piso in pisos:
        p = piso.get(chave)
        if not p or not antes["valor"]:
            continue
        difs.append(100.0 * abs(p["valor"] - antes["valor"]) / antes["valor"])
        if antes["segundo"] and p["segundo"] is not None:
            difs2.append(100.0 * abs(p["segundo"] - antes["segundo"]) / antes["segundo"])
    return (max(difs) if difs else None), (max(difs2) if difs2 else 0.0), len(difs)


def comparar(args):
    antes, depois = ler(args.antes), ler(args.depois)
    pisos = [ler(caminho) for caminho in args.piso]
    for caminho, piso in zip(args.piso, pisos):
        if not any(chave in antes for chave in piso):
            print(f"aviso: o piso {caminho} não tem nenhuma medida com o nome das do antes"
                  " (os nomes das capturas são os mesmos?)", file=sys.stderr)
    minimo = args.ruido if args.ruido is not None else RUIDO_MINIMO
    suposto = args.ruido if args.ruido is not None else RUIDO_SUPOSTO
    comuns = [k for k in antes if k in depois]
    if not comuns:
        print("nenhuma medida com o mesmo nome nas duas rodadas. Antes:")
        mostrar(antes)
        print("Depois:")
        mostrar(depois)
        return 1
    largura = min(78, max(len(k) for k in comuns))
    largura_tipo = max(len(TIPOS[antes[k]["tipo"]][0]) for k in comuns)
    print(f"{'medida':<{largura}}  {'tipo':<{largura_tipo}}  {'antes':>11} {'depois':>11} {'dif':>11} {'dif %':>8}  "
          f"{'segundo número':<24}  veredito")
    relatorio, caro, mais_memoria, tem_vram = [], 0, 0, False
    supostas = com_piso = com_um_piso = 0
    for chave in comuns:
        a, d = antes[chave], depois[chave]
        rotulo, unidade, primeiro_e, segundo_e = TIPOS[a["tipo"]]
        dif = d["valor"] - a["valor"]
        pct = 100.0 * dif / a["valor"] if a["valor"] else 0.0
        ruido = origem = None
        if a["tipo"] == "vsync":
            veredito = "fora da comparação (VSync ligado)"
        elif a["tipo"] == "vram":
            tem_vram = True
            if dif > LIMITE_VRAM_MB:
                veredito = f"MAIS MEMÓRIA (+{dif:.0f} MB no pico)"
                mais_memoria += 1
            elif dif < -LIMITE_VRAM_MB:
                veredito = f"menos memória ({dif:.0f} MB no pico)"
            else:
                veredito = f"igual (até {LIMITE_VRAM_MB:.0f} MB de diferença no pico)"
        elif a["tipo"] == "memoria":
            veredito = "sem critério para memória de CPU: informe a diferença"
        else:
            medido, medido2, quantos = ruido_medido(chave, a, pisos)
            if medido is None:
                ruido, ruido2, como, origem = suposto, suposto * 2.0, "suposto ", "suposto"
                supostas += 1
            else:
                ruido, ruido2, como, origem = max(minimo, medido), max(minimo * 2.0, medido2), "", f"{quantos} piso(s)"
                com_piso += 1
                com_um_piso += quantos == 1
            tem_p95 = segundo_e == "p95" and bool(a["segundo"]) and d["segundo"] is not None
            dif2 = 100.0 * (d["segundo"] - a["segundo"]) / a["segundo"] if tem_p95 else 0.0
            if abs(pct) <= ruido and abs(dif2) <= ruido2:
                veredito = f"igual (dentro do ruído {como}de {pct_curto(ruido)}%)"
            elif pct > ruido:
                veredito = f"MAIS CARO (ruído {como}{pct_curto(ruido)}%)"
                caro += 1
            elif pct < -ruido:
                veredito = f"mais barato (ruído {como}{pct_curto(ruido)}%)"
            elif dif2 > 0:
                veredito = f"{primeiro_e} igual, PIORES QUADROS MAIS LENTOS (p95 {dif2:+.0f}%, folga {como}de {pct_curto(ruido2)}%)"
                caro += 1
            else:
                veredito = f"{primeiro_e} igual, piores quadros mais rápidos (p95 {dif2:+.0f}%, folga {como}de {pct_curto(ruido2)}%)"
        casas = casas_de(a)
        segundos = ""
        if segundo_e and (a["segundo"] is not None or d["segundo"] is not None):
            segundos = (f"{segundo_e} {sem_unidade(a['segundo'], unidade, casas)} → "
                        f"{sem_unidade(d['segundo'], unidade, casas)}")
        lotes = ""
        if "lotes_natureza" in a or "lotes_natureza" in d:
            pares = [(nome, a.get(coluna, "-"), d.get(coluna, "-"))
                     for nome, coluna in (("lotes", "lotes_natureza"), ("instâncias", "instancias_natureza"))]
            lotes = "  [" + ", ".join(f"{nome} {x}" if x == y else f"{nome} {x} → {y}" for nome, x, y in pares) + "]"
        print(f"{chave:<{largura}}  {rotulo:<{largura_tipo}}  {formato(a['valor'], unidade, casas):>11} "
              f"{formato(d['valor'], unidade, casas):>11} {formato(dif, unidade, casas, True):>11} {pct:>+7.1f}%  "
              f"{segundos:<24}  {veredito}{lotes}")
        relatorio.append({"medida": chave, "tipo": rotulo, "unidade": unidade, "antes": para_json(a),
                          "depois": para_json(d), "dif": dif, "dif_pct": pct, "ruido_pct": ruido,
                          "ruido_de": origem, "veredito": veredito})
    for rotulo, lista in (("antes", [k for k in antes if k not in depois]), ("depois", [k for k in depois if k not in antes])):
        if lista:
            resto = f" e mais {len(lista) - 8}" if len(lista) > 8 else ""
            print(f"só no {rotulo} ({len(lista)}): {', '.join(lista[:8])}{resto}")

    print(f"\n{caro} medida(s) de tempo pioraram além do ruído; {mais_memoria} captura(s) com MAIS MEMÓRIA de vídeo.")
    if com_piso:
        print(f"Ruído medido em {com_piso} medida(s): a maior diferença entre o antes e cada piso, nunca menos de"
              f" {minimo:g}% (no p95, {minimo * 2:g}%).")
    if com_um_piso:
        print(f"Em {com_um_piso} dela(s) o ruído veio de um piso só, que é uma amostra só: outra medida do executável"
              " antigo, passada em mais um --piso, deixa o veredito mais firme.")
    if supostas and pisos:
        print(f"{supostas} medida(s) de tempo não estão em nenhum piso: nelas o ruído foi SUPOSTO em {suposto:g}%"
              f" (no p95, {suposto * 2:g}%).")
    elif supostas and args.ruido is not None:
        print(f"Sem --piso, o ruído foi SUPOSTO em {suposto:g}% (no p95, {suposto * 2:g}%), como pedido em --ruido.")
    elif supostas:
        print(f"Sem --piso, o ruído foi SUPOSTO em {suposto:g}% (no p95, {suposto * 2:g}%): é o pior medido nesta máquina"
              " no mesmo executável, em 23/12/2026. Meça de novo o executável do antes e passe a pasta em --piso para"
              " saber o ruído de hoje.")
    if tem_vram:
        print(f"Memória de vídeo: comparada pelo pico, em MB; até {LIMITE_VRAM_MB:.0f} MB de diferença é 'igual'.")
    if args.json:
        gravar_json(args.json, relatorio)
    return 0


def main():
    console_utf8()
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("entradas", nargs="*", help="pastas ou arquivos de uma rodada só")
    ap.add_argument("--antes", help="pasta da rodada do executável antigo")
    ap.add_argument("--depois", help="pasta da rodada do executável novo")
    ap.add_argument("--piso", action="append", default=[],
                    help="outra medida do executável antigo; pode vir mais de uma vez. O ruído de cada medida é a"
                         " maior diferença entre o antes e os pisos")
    ap.add_argument("--ruido", type=float,
                    help="ruído em %%: com --piso, o mínimo de cada medida (padrão 6); sem --piso, o ruído suposto"
                         " (padrão 25,6)")
    ap.add_argument("--json", help="grava a tabela neste arquivo")
    args = ap.parse_args()

    if bool(args.antes) != bool(args.depois):
        erro("use --antes e --depois juntos")
    if args.ruido is not None and args.ruido < 0:
        erro("--ruido não pode ser negativo")
    args.json = da_raiz(args.json)
    if args.json and os.path.isdir(args.json):
        erro(f"--json pede um arquivo e {args.json} é uma pasta")
    if args.antes:
        if args.entradas:
            erro("com --antes e --depois não passe pasta solta (para o ruído, use --piso)")
        args.antes, args.depois = da_raiz(args.antes), da_raiz(args.depois)
        args.piso = [da_raiz(caminho) for caminho in args.piso]
        return comparar(args)

    if args.piso:
        erro("--piso só vale com --antes e --depois")
    if not args.entradas:
        erro("passe uma pasta de rodada, ou --antes e --depois")
    entradas = [da_raiz(entrada) for entrada in args.entradas]
    pastas = [os.path.abspath(entrada if os.path.isdir(entrada) else os.path.dirname(entrada)) for entrada in entradas]
    try:
        comum = os.path.commonpath(pastas)
    except ValueError:  # discos diferentes
        comum = None
    tudo = {}
    for entrada, pasta in zip(entradas, pastas):
        medidas = ler(entrada)
        # Rodadas diferentes repetem os nomes: com mais de uma entrada, cada medida leva a pasta dela na frente.
        prefixo = (os.path.relpath(pasta, comum) if comum else pasta).replace("\\", "/") + "/" if len(entradas) > 1 else ""
        prefixo = "" if prefixo == "./" else prefixo
        for chave, medida in medidas.items():
            nova, indice = prefixo + chave, 2
            while nova in tudo:
                nova = f"{prefixo}{chave} #{indice}"
                indice += 1
            tudo[nova] = medida
    mostrar(tudo)
    if args.json:
        gravar_json(args.json, {chave: para_json(medida) for chave, medida in tudo.items()})
    return 0


if __name__ == "__main__":
    sys.exit(main())

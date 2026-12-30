"""Bateria: roda capturas do executável respeitando os limites da máquina e junta o resultado.

Abrir o jogo na mão dá certo uma vez; numa rodada de autocrítica são várias capturas, com dois
heróis, e é fácil esquecer o log, abrir janelas demais ou deixar um jogo preso aberto. Este
programa confere os roteiros, espera vaga, abre no máximo 2 janelas, dá um log e um tempo limite
a cada captura, fixa o tamanho da janela e no fim diz o que saiu, o que falhou e quanto custou.

Rode da raiz do repositório. Cada captura é "nome:bandeiras"; o nome vira a pasta e o prefixo
dos arquivos.
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes "est:-zxestavel"
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --herois kaya,anahi "rosto:-zxponto roteiros/rosto-volta-da-luz.txt"
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --gpu "luz:-zxponto Builds/vis/<assunto>/luz.txt"
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes "bench:-zxbench"
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --exe Builds/vis/<assunto>/exe-antes/Exzel.exe --saida Builds/vis/<assunto>/antes "est:-zxestavel"
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --ensaio --saida Builds/vis/<assunto>/antes "est:-zxestavel"

Caminhos. Dentro do repositório, caminho relativo parte da raiz do repositório, não importa de
onde o programa foi chamado; fora dele, da pasta atual. O roteiro do -zxponto é procurado nessa
ordem: raiz do repositório, pasta da skill, roteiros/ da skill (por isso roteiros/x.txt funciona).
Roteiro feito para uma volta fica em Builds/vis/<assunto>/<nome>.txt. Caminho com espaço precisa de
aspas dentro da captura: "t:-zxponto \\"D:/pasta com espaço/x.txt\\"". O -zxbench recebe a pasta da
captura no lugar do -zxshot. Não passe -zxshot nem -logFile: o programa já passa.

--ensaio não grava nada: não cria pasta e não toca no bateria.json. Confere os roteiros, mostra os
comandos e diz se há vaga agora ("vaga agora: sim" ou "vaga agora: não (motivo)").

Regras que ele cumpre (são do dono do projeto, não do programa):
  - no máximo 2 janelas do jogo ao mesmo tempo, de qualquer sessão (conta Exzel.exe, Zeldexile.exe
    e o nome de --exe), e 5 processos de Unity e jogo somados (os importadores AssetImportWorker
    entram nessa soma);
  - não captura enquanto houver um Unity em modo batch (testes ou build de outra sessão), a menos
    que se passe --com-unity. Importador não conta como batch. Unity que não mostra a linha de
    comando conta. Se a lista de processos falhar, não há vaga;
  - --espera é o tempo de espera por vaga da bateria inteira, não de cada captura. Quando ele
    acaba, a captura da vez e as que faltam saem na hora com código 3;
  - captura que mede custo (roteiro com a ordem medir, ou bandeira -zxbench ou -zxcusto) roda
    sozinha: nenhuma outra janela desta bateria abre junto, e ela espera fecharem as que a
    bateria abriu. Outra captura que escreva custo no log (por exemplo -zxvale, -zxqueda, -zxlago,
    -zxcabelo, -zxmoradores) não é separada: se rodou com outra janela desta bateria, sai um
    aviso, e a medida só vale repetida com --paralelo 1;
  - duas baterias em sessões diferentes não abrem ao mesmo tempo (tranca em arquivo na pasta
    temporária do usuário);
  - tudo sai dentro da pasta de --saida, que deve ficar em Builds/ (fora do git).

O que fica em --saida:
  <nome>/<nome>.log e as imagens da captura; com --gpu, <nome>/<nome>-gpu.csv;
  bateria.json, que soma: guarda as capturas de outros nomes que já estavam lá e troca as de mesmo
  nome que abriram nesta rodada. No topo, "exe", "build" (o mais novo de três arquivos de <nome do exe>_Data,
  que é o que muda a cada build; a data do .exe não muda) e "janela" são os da última rodada; cada
  captura guarda os seus.
Imagem conta pela data: vale o arquivo criado ou regravado depois que a captura abriu, então repetir
na mesma pasta funciona. Com --gpu, a memória de vídeo se lê pelo pico e pelo patamar (mediana das
amostras com pelo menos 90% do pico); a mediana de todas as amostras inclui a carga do jogo e fica
no arquivo só por causa dos arquivos antigos. Sai uma amostra a cada 2 s, mais ou menos, e a primeira
só depois dos 4 s de abertura: captura curta tem poucas amostras. O resumo traz também o uso 3D dos
outros programas e quantos Unity e jogos de outras sessões havia no início e no fim.

Código de saída do programa:
  0 = todas abriram, saíram com 0 e deixaram imagem (ou bench.csv / custo.csv);
  1 = alguma falhou;
  2 = erro de uso (opção inválida, executável que não existe, captura sem nome, nomes repetidos);
  3 = não houve vaga dentro de --espera.
Código de cada captura (coluna "saída"): 0 = o jogo saiu bem; 1 costuma ser uma checagem do jogo
que falhou (veja o log dela); 2 = não abriu, por erro no roteiro ou no comando, ou o programa
tropeçou nela (o erro vem escrito); 3 = sem vaga; 124 = estourou --tempo e foi fechada.
Saída 0 sem imagem reprova, a não ser que a captura tenha deixado bench.csv ou custo.csv.
"""
import argparse
import csv
import datetime
import io
import json
import os
import re
import shlex
import statistics
import subprocess
import sys
import tempfile
import threading
import time

from _comum import RAIZ, SKILL, console_utf8, da_raiz

try:
    import msvcrt
except ImportError:  # fora do Windows não há jogo para abrir, mas o ensaio ainda roda
    msvcrt = None

EXE_PADRAO = os.path.join(RAIZ, "Builds", "Windows", "Exzel.exe")
JANELA_PADRAO = "1600x900"
SEM_ZXSHOT = ("-zxbench",)
MEDE_CUSTO = ("-zxbench", "-zxcusto")
MEDIDAS = ("bench.csv", "custo.csv")  # além de <nome>.csv, o que -zxgait e -zxstride deixam
IMAGENS = (".png", ".jpg", ".jpeg")
NOMES_FIXOS = ("unity.exe", "exzel.exe", "zeldexile.exe")
LIMITE_DE_PROCESSOS = 5
PAUSA_DE_ABERTURA = 4.0  # segundos com a tranca na mão depois de abrir, para o próximo ver este processo
PASSO_DA_ESPERA = 10.0  # segundos entre duas consultas de vaga
FOLGA_DO_RELOGIO = 0.05
TRANCA_DA_MAQUINA = os.path.join(tempfile.gettempdir(), "exzel-bateria.lock")
tranca_de_abertura = threading.Lock()


class ErroDeCaptura(Exception):
    """Problema que o programa sabe explicar; vira código 2 na linha da captura."""


def plural(n, um, varios):
    return f"{n} {um if n == 1 else varios}"


def agora_iso(instante=None):
    quando = datetime.datetime.fromtimestamp(instante if instante is not None else time.time())
    return quando.astimezone().isoformat(timespec="seconds")


def data_do_build(exe):
    """Data do build: o mais novo de globalgamemanagers, boot.config e Zeldexile.Runtime.dll em _Data, ou None.

    O build regrava a pasta _Data e deixa o .exe como estava, então é essa data que diz de quando é o jogo.
    """
    dados = os.path.join(os.path.dirname(exe), os.path.splitext(os.path.basename(exe))[0] + "_Data")
    datas = []
    for marca in ("globalgamemanagers", "boot.config", os.path.join("Managed", "Zeldexile.Runtime.dll")):
        try:
            datas.append(os.path.getmtime(os.path.join(dados, marca)))
        except OSError:
            pass
    return agora_iso(max(datas)) if datas else None


# ---------------------------------------------------------------------------------------------
# Processos e vaga


def processos(exe=None):
    """[(pid, nome, linha de comando)] de Unity e do jogo. Levanta erro se o Windows não responder.

    Vigia Unity.exe, Exzel.exe, Zeldexile.exe e o nome do executável passado. Linha de comando
    vazia quer dizer que o Windows não disse (processo de outro usuário ou elevado, ou lista
    tirada do tasklist): quem chama trata o vazio como o pior caso.
    """
    nomes = set(NOMES_FIXOS)
    if exe:
        nomes.add(os.path.basename(exe).lower())
    filtro = " OR ".join("Name='" + n.replace("\\", "\\\\").replace("'", "\\'") + "'" for n in sorted(nomes))
    comando = ("$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8; "
               "Get-CimInstance Win32_Process -Filter '" + filtro.replace("'", "''") + "' | "
               "ForEach-Object { '{0}|{1}|{2}' -f $_.ProcessId, $_.Name, $_.CommandLine }; 'FIM'")
    try:
        r = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", comando],
                           capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=30)
        linhas = [l.strip().lstrip("\ufeff") for l in (r.stdout or "").splitlines()]
        if r.returncode == 0 and "FIM" in linhas:
            achados = []
            for linha in linhas:
                partes = linha.split("|", 2)
                if len(partes) == 3 and partes[0].isdigit():
                    achados.append((int(partes[0]), partes[1], partes[2]))
            return achados
        motivo = f"o PowerShell saiu com {r.returncode}: " + " ".join((r.stderr or r.stdout or "sem saída").split())[:160]
    except Exception as erro:
        motivo = f"PowerShell: {type(erro).__name__}: {erro}"[:200]
    # Reserva: o tasklist dá os nomes, não as linhas de comando.
    try:
        r = subprocess.run(["tasklist", "/FO", "CSV", "/NH"], capture_output=True, text=True, errors="replace",
                           timeout=30)
    except Exception as erro:
        raise RuntimeError(f"{motivo}; tasklist: {type(erro).__name__}: {erro}"[:400])
    if r.returncode != 0 or not (r.stdout or "").strip():
        raise RuntimeError(f"{motivo}; o tasklist saiu com {r.returncode} e não listou nada"[:400])
    achados = []
    for campos in csv.reader(io.StringIO(r.stdout)):
        if len(campos) > 1 and campos[0].lower() in nomes and campos[1].strip().isdigit():
            achados.append((int(campos[1]), campos[0], ""))
    return achados


def separar(lista):
    """(jogos, Unity, Unity em batch, importadores). Unity sem linha de comando conta como batch."""
    jogos = [p for p in lista if p[1].lower() != "unity.exe"]
    unitys = [p for p in lista if p[1].lower() == "unity.exe"]
    importadores = [p for p in unitys if "assetimportworker" in p[2].lower()]
    em_batch = [p for p in unitys if p not in importadores
                and ("-batchmode" in p[2].lower() or not p[2].strip())]
    return jogos, unitys, em_batch, importadores


def olhar_vaga(paralelo, com_unity, exe=None):
    """(há vaga, motivo, lista de processos ou None). Na dúvida, não há vaga."""
    try:
        lista = processos(exe)
    except Exception as erro:
        return False, f"não consegui listar os processos e na dúvida não abro ({erro})", None
    jogos, unitys, em_batch, _ = separar(lista)
    if len(jogos) >= paralelo:
        return False, plural(len(jogos), "janela do jogo aberta", "janelas do jogo abertas"), lista
    if len(jogos) + len(unitys) + 1 > LIMITE_DE_PROCESSOS:
        return False, (f"{len(jogos) + len(unitys)} processos de Unity e jogo abertos "
                       f"(com mais um passaria de {LIMITE_DE_PROCESSOS})"), lista
    if em_batch and not com_unity:
        mudos = sum(1 for p in em_batch if not p[2].strip())
        resto = f"; {mudos} sem linha de comando, que conto como batch" if mudos else ""
        return False, f"{len(em_batch)} Unity em batch (testes ou build de outra sessão{resto})", lista
    return True, "", lista


def ha_vaga(paralelo, com_unity, exe=None):
    livre, motivo, _ = olhar_vaga(paralelo, com_unity, exe)
    return livre, motivo


def contar_alheios(lista, meus):
    """Unity e jogos que esta bateria não abriu. None se a lista não veio."""
    if lista is None:
        return None
    jogos, unitys, _, _ = separar([p for p in lista if p[0] not in meus])
    return {"unity": len(unitys), "jogos": len(jogos)}


def pegar_tranca_da_maquina(segundos=20.0):
    """Tranca que vale entre sessões: quem a tem confere a vaga e abre o jogo.

    Devolve ("ok", arquivo), ("ocupada", None) se outra bateria ficou com ela o tempo todo, ou
    ("sem", motivo) se não dá para trancar (aí só vale a tranca deste processo).
    """
    if msvcrt is None:
        return "sem", "este sistema não tem msvcrt"
    try:
        arquivo = open(TRANCA_DA_MAQUINA, "a+b")
    except OSError as erro:
        return "sem", str(erro)
    limite = time.monotonic() + segundos
    while True:
        try:
            arquivo.seek(0)
            msvcrt.locking(arquivo.fileno(), msvcrt.LK_NBLCK, 1)
            return "ok", arquivo
        except OSError:
            if time.monotonic() >= limite:
                arquivo.close()
                return "ocupada", None
            time.sleep(0.5)


def soltar_tranca_da_maquina(arquivo):
    if arquivo is None:
        return
    try:
        arquivo.seek(0)
        msvcrt.locking(arquivo.fileno(), msvcrt.LK_UNLCK, 1)
    except OSError:
        pass
    arquivo.close()


class Rodada:
    """O que as capturas de uma bateria dividem: a espera que resta e os jogos que ela abriu."""

    def __init__(self, minutos):
        self.resta = minutos * 60.0
        self.desistiu = threading.Event()
        self.motivo = ""
        self.abertos = {}
        self.juntas = {}
        self.sem_tranca = False
        self.tranca = threading.Lock()

    def pids(self):
        with self.tranca:
            return set(self.abertos.values())

    def abriu(self, nome, pid):
        with self.tranca:
            self.juntas.setdefault(nome, set())
            for outra in self.abertos:
                self.juntas[outra].add(nome)
                self.juntas[nome].add(outra)
            self.abertos[nome] = pid

    def fechou(self, nome):
        with self.tranca:
            self.abertos.pop(nome, None)
            return sorted(self.juntas.pop(nome, ()))


def abrir_com_vaga(tarefa, args, rodada):
    """Espera a vaga dentro do tempo que resta à bateria e abre o jogo. None se desistiu.

    Chame com a tranca_de_abertura na mão: uma captura abre por vez, para a contagem valer.
    """
    avisado = None
    while True:
        comeco = time.monotonic()
        estado, tranca = pegar_tranca_da_maquina()
        if estado == "sem":
            if not rodada.sem_tranca:
                print(f"aviso: sem tranca entre sessões ({tranca}); duas baterias podem abrir juntas", flush=True)
                rodada.sem_tranca = True
            tranca = None
        try:
            if estado == "ocupada":
                livre, motivo, lista = False, "outra bateria está abrindo o jogo", None
            else:
                livre, motivo, lista = olhar_vaga(args.paralelo, args.com_unity, args.exe)
            if livre:
                os.makedirs(tarefa["pasta"], exist_ok=True)
                antes = fotografar_pasta(tarefa["pasta"])
                meus = rodada.pids()
                inicio = time.time()
                processo = subprocess.Popen(tarefa["comando"], cwd=os.path.dirname(args.exe),
                                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                rodada.abriu(tarefa["nome"], processo.pid)
                time.sleep(PAUSA_DE_ABERTURA)
                return processo, inicio, antes, lista, meus
        finally:
            soltar_tranca_da_maquina(tranca)
        if rodada.resta <= 0:
            rodada.motivo = motivo
            rodada.desistiu.set()
            print(f"sem vaga em {args.espera:g} min de espera da bateria: {motivo}", flush=True)
            return None
        if motivo != avisado:
            resta = f"{rodada.resta / 60.0:.0f} min" if rodada.resta >= 90 else f"{rodada.resta:.0f} s"
            print(f"esperando vaga para {tarefa['nome']}: {motivo} (desisto em {resta})", flush=True)
            avisado = motivo
        time.sleep(max(0.0, min(PASSO_DA_ESPERA, rodada.resta)))
        rodada.resta -= time.monotonic() - comeco


# ---------------------------------------------------------------------------------------------
# Roteiro do -zxponto

NUMERO = re.compile(r"[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$")
# ordem: (mínimo de palavras, máximo, posições que são número, posições que aceitam "~" na frente)
ORDENS = {
    "heroi": (5, 5, (1, 2, 3, 4), (2,)),
    "foto": (9, 10, (2, 3, 4, 5, 6, 7, 8, 9), (4, 7)),
    "espera": (2, 2, (1,), ()),
    "rocha": (5, 5, (2, 3, 4), ()),
    "jogo": (2, 2, (), ()),
    "medir": (2, 2, (), ()),
    "tempo": (2, 2, (), ()),
    "portas": (2, 2, (), ()),
    "janelas": (2, 2, (), ()),
    "cantos": (2, 2, (), ()),
    "vivos": (1, 1, (), ()),
}
ESCOLHAS = {
    "tempo": ("Clear", "Cloudy", "Rain", "Storm"),
    "portas": ("abertas", "fechadas"),
    "janelas": ("abertas", "fechadas"),
    "cantos": ("fora", "dentro"),
}
DEIXA_ARQUIVO = ("foto", "jogo", "rocha")
DEIXA_RESULTADO = DEIXA_ARQUIVO + ("medir",)


def ler_texto(caminho):
    """Texto do roteiro como o jogo o lê (File.ReadAllLines), e o nome da codificação.

    O jogo reconhece UTF-8, com ou sem BOM, e UTF-16 e UTF-32 com BOM. Em ANSI ele não falha:
    troca cada letra com acento por um sinal de erro, e aqui acontece o mesmo.
    """
    with open(caminho, "rb") as arquivo:
        dados = arquivo.read()
    if dados.startswith((b"\xff\xfe\x00\x00", b"\x00\x00\xfe\xff")):
        return dados.decode("utf-32", errors="replace"), "UTF-32"
    if dados.startswith((b"\xff\xfe", b"\xfe\xff")):
        return dados.decode("utf-16", errors="replace"), "UTF-16"
    if dados.startswith(b"\xef\xbb\xbf"):
        return dados[3:].decode("utf-8", errors="replace"), "UTF-8 com BOM"
    try:
        return dados.decode("utf-8"), "UTF-8"
    except UnicodeDecodeError:
        return dados.decode("utf-8", errors="replace"), "ANSI"


def examinar_roteiro(caminho):
    """(problemas, ordens usadas). Problema é o que faz o jogo ficar aberto ou ignorar a linha sem avisar."""
    texto, _ = ler_texto(caminho)
    if "\x00" in texto:
        return ["o arquivo tem bytes nulos (UTF-16 sem BOM, ou não é texto): o jogo não o leria. Salve em UTF-8"], []
    problemas, ordens, nomes = [], [], {}
    for numero, linha in enumerate(re.split(r"\r\n|\r|\n", texto), 1):
        if not linha.strip(" \t") or linha.lstrip(" \t").startswith("#"):
            continue  # o jogo pula linha vazia e comentário, com tabulação ou não

        def acusar(recado):
            problemas.append(f"linha {numero}: {recado}")

        if "\t" in linha:
            acusar("tabulação não separa palavras: o jogo ignora a linha; use espaço")
            continue
        palavras = [p for p in linha.split(" ") if p]
        ordem = palavras[0]
        if ordem not in ORDENS:
            if ordem.lower() in ORDENS:
                acusar(f"'{ordem}' tem maiúscula: o jogo só conhece '{ordem.lower()}' e ignora a linha")
            else:
                acusar(f"ordem desconhecida '{ordem[:30]}' (o jogo a ignora sem avisar)")
            continue
        ordens.append(ordem)
        minimo, maximo, numericas, com_til = ORDENS[ordem]
        if any("\ufffd" in p for p in palavras[:maximo]):
            acusar("letra com acento fora do UTF-8 (arquivo salvo em ANSI): o jogo a troca por um sinal de erro; "
                   "salve em UTF-8 ou tire o acento")
        if ordem == "vivos":
            if linha != "vivos":
                acusar("a linha tem de ser só 'vivos', sem espaço nem mais nada: do jeito que está o jogo a ignora "
                       "e os inimigos ficam dormindo")
            continue
        if len(palavras) < minimo:
            acusar(f"'{ordem}' pede {plural(minimo - 1, 'argumento', 'argumentos')} e veio com {len(palavras) - 1} "
                   "(o jogo trava aberto)")
            continue
        # Comentário no fim da linha que cai num campo numérico: um recado só, o verdadeiro.
        cerquilha = next((i for i, p in enumerate(palavras[1:maximo], 1) if p.startswith("#")), None)
        if cerquilha in numericas:
            lugar = "campo de visão" if ordem == "foto" and cerquilha == 9 else f"{cerquilha}º argumento"
            acusar(f"comentário no fim da linha: o jogo lê o '#' como {lugar} de '{ordem}' e trava aberto; "
                   "ponha o comentário na linha de cima")
            continue
        sobra = palavras[maximo:]
        if sobra and not sobra[0].startswith("#") and cerquilha is None:
            acusar(f"'{ordem}' tem palavras demais ('{' '.join(sobra)[:40]}'): o jogo ignora o que sobra. "
                   "Nome com espaço?")
        for posicao in numericas:
            if posicao >= len(palavras):
                continue
            palavra = palavras[posicao]
            valor = palavra[1:] if posicao in com_til and palavra.startswith("~") else palavra
            if NUMERO.match(valor):
                if ordem == "rocha" and posicao == 3 and float(valor) <= -1:
                    acusar(f"'{palavra}': a pedra não pode ter número negativo (o jogo trava aberto)")
                continue
            if "," in valor and NUMERO.match(valor.replace(",", "")):
                acusar(f"'{palavra}' tem vírgula: o jogo lê {valor.replace(',', '')}; o roteiro só aceita ponto")
            elif palavra == "~":
                acusar("'~' sozinho: falta a altura depois do til (o jogo trava aberto)")
            else:
                acusar(f"'{palavra[:30]}' não é número (o jogo trava aberto)")
        if ordem in ESCOLHAS and palavras[1] not in ESCOLHAS[ordem]:
            if ordem != "tempo":
                efeito = f"o jogo trata como '{ESCOLHAS[ordem][1]}'"
            elif palavras[1].lstrip("+-").isdigit():
                efeito = "o jogo aceita o número e fica com um clima que não existe"
            else:
                efeito = "o jogo trava aberto"
            acusar(f"'{ordem} {palavras[1][:30]}' não existe ({', '.join(ESCOLHAS[ordem])}): {efeito}")
        if ordem in DEIXA_RESULTADO:
            nome = palavras[1]
            if re.search(r'[<>:"/\\|?*]', nome):
                acusar(f"o nome '{nome[:40]}' tem sinal que não entra em nome de arquivo")
            if ordem in DEIXA_ARQUIVO:
                if nome.lower() in nomes:
                    acusar(f"o nome '{nome[:40]}' já foi usado na linha {nomes[nome.lower()]}: "
                           "a segunda imagem apaga a primeira")
                else:
                    nomes[nome.lower()] = numero
    if not any(o in DEIXA_RESULTADO for o in ordens) and not problemas:
        problemas.append("o roteiro não tem foto, jogo, rocha nem medir: o jogo sairia com 0 sem deixar nada")
    return problemas, ordens


def conferir_roteiro(caminho):
    """Erros que fazem o jogo ficar aberto ou ignorar a linha sem avisar."""
    return examinar_roteiro(caminho)[0]


def eh_bandeira(palavra):
    return re.match(r"-[A-Za-z]", palavra) is not None


def achar_roteiro(palavra):
    """Caminho absoluto do roteiro. Relativo: raiz do repositório, pasta da skill, roteiros/ da skill."""
    if os.path.isabs(palavra):
        candidatos = [palavra]
    else:
        candidatos = [da_raiz(palavra), os.path.join(RAIZ, palavra), os.path.join(SKILL, palavra),
                      os.path.join(SKILL, "roteiros", palavra)]
    for candidato in candidatos:
        if os.path.isfile(candidato):
            return os.path.abspath(candidato)
    if any(os.path.isdir(c) for c in candidatos):
        raise ErroDeCaptura(f"o roteiro '{palavra}' é uma pasta, não um arquivo")
    onde = "" if os.path.isabs(palavra) else " (procurei na raiz do repositório, na pasta da skill e em roteiros/)"
    raise ErroDeCaptura(f"roteiro não encontrado: {palavra}{onde}")


def preparar(nome, bandeiras, args):
    """Resolve e confere os roteiros e monta o comando de uma captura. Não grava nada."""
    for proibida in ("-zxshot", "-logfile"):
        if any(b.lower() == proibida for b in bandeiras):
            raise ErroDeCaptura(f"tire {proibida} da captura: o programa já passa o dele")
    if "-zxcusto" in bandeiras and "-zxbench" not in bandeiras:
        raise ErroDeCaptura("-zxcusto só funciona junto de -zxbench: use \"nome:-zxbench -zxcusto\"")
    prontas, mede = list(bandeiras), any(b in MEDE_CUSTO for b in bandeiras)
    for i, palavra in enumerate(bandeiras):
        if palavra != "-zxponto":
            continue
        if i + 1 >= len(bandeiras) or eh_bandeira(bandeiras[i + 1]):
            raise ErroDeCaptura("falta o arquivo do roteiro depois de -zxponto")
        if i + 2 < len(bandeiras) and not eh_bandeira(bandeiras[i + 2]):
            raise ErroDeCaptura(
                f"o caminho do roteiro foi partido por um espaço ('{bandeiras[i + 1]}' e depois '{bandeiras[i + 2]}'). "
                "Ponha o caminho entre aspas dentro da captura (\"nome:-zxponto \\\"D:/pasta com espaço/x.txt\\\"\") "
                "ou use o caminho relativo à raiz do repositório")
        caminho = achar_roteiro(bandeiras[i + 1])
        problemas, ordens = examinar_roteiro(caminho)
        if problemas:
            resto = f"\n      (e mais {len(problemas) - 8})" if len(problemas) > 8 else ""
            raise ErroDeCaptura(f"{os.path.basename(caminho)}: " + plural(len(problemas), "problema", "problemas")
                                + "\n      " + "\n      ".join(problemas[:8]) + resto)
        mede = mede or "medir" in ordens
        prontas[i + 1] = caminho
    pasta = os.path.join(args.saida, nome)
    log = os.path.join(pasta, f"{nome}.log")
    if any(b in SEM_ZXSHOT for b in prontas):
        indice = next(i for i, b in enumerate(prontas) if b in SEM_ZXSHOT)
        comando = [args.exe] + prontas[:indice + 1] + [pasta] + prontas[indice + 1:]
    else:
        comando = [args.exe, "-zxshot", os.path.join(pasta, f"{nome}.png")] + prontas
    if args.janela != "nativa":
        largura, altura = args.janela.split("x")
        comando += ["-screen-width", largura, "-screen-height", altura, "-screen-fullscreen", "0"]
    comando += ["-logFile", log]
    return {"nome": nome, "pasta": pasta, "log": log, "comando": comando, "custo": mede}


# ---------------------------------------------------------------------------------------------
# Memória de vídeo e uso de GPU


def amostrar_gpu(pid, parar, resultado, intervalo=1.0):
    """Memória de vídeo e uso de GPU do processo, pelas classes de contador do Windows.

    Cada amostra é (instante, dedicada MB, compartilhada MB, uso 3D do processo %, uso 3D dos
    outros processos %). Cada leitura abre um PowerShell: o passo real é maior que `intervalo`.
    """
    comando = (
        "$m = Get-CimInstance Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory | "
        f"Where-Object {{ $_.Name -like 'pid_{pid}_*' }}; "
        "$t = Get-CimInstance Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine | "
        "Where-Object { $_.Name -like '*engtype_3D' }; "
        f"$e = $t | Where-Object {{ $_.Name -like 'pid_{pid}_*' }}; "
        "'{0}|{1}|{2}|{3}' -f (($m | Measure-Object DedicatedUsage -Sum).Sum), "
        "(($m | Measure-Object SharedUsage -Sum).Sum), (($e | Measure-Object UtilizationPercentage -Sum).Sum), "
        "(($t | Measure-Object UtilizationPercentage -Sum).Sum)")

    def numero(texto):
        return float((texto.strip() or "0").replace(",", "."))

    while not parar.is_set():
        try:
            saida = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", comando],
                                   capture_output=True, text=True, errors="replace", timeout=20).stdout.strip()
            partes = saida.split("|")
            if len(partes) == 4 and partes[0].strip():
                uso = numero(partes[2])
                resultado.append((time.time(), numero(partes[0]) / 1048576.0, numero(partes[1]) / 1048576.0,
                                  uso, max(0.0, numero(partes[3]) - uso)))
        except Exception:
            pass
        parar.wait(intervalo)


def resumir_gpu(amostras):
    """Pico, patamar e medianas das amostras de amostrar_gpu.

    Patamar = amostras com memória dedicada de pelo menos 90% do pico: deixa de fora a carga do
    jogo e a saída. vram_mediana_mb e uso3d_mediano_pct são de todas as amostras, como nos
    arquivos antigos, e por isso mudam com a duração da captura.
    """
    dedicada = [a[1] for a in amostras]
    uso = sorted(a[3] for a in amostras)
    outros = sorted(a[4] for a in amostras)
    pico = max(dedicada)
    patamar = [a for a in amostras if a[1] >= 0.9 * pico]
    return {"amostras": len(amostras), "amostras_patamar": len(patamar),
            "vram_pico_mb": round(pico, 1),
            "vram_patamar_mb": round(statistics.median(a[1] for a in patamar), 1),
            "vram_mediana_mb": round(sorted(dedicada)[len(dedicada) // 2], 1),
            "uso3d_patamar_pct": round(statistics.median(a[3] for a in patamar), 1),
            "uso3d_mediano_pct": round(uso[len(uso) // 2], 1), "uso3d_pico_pct": round(uso[-1], 1),
            "uso3d_outros_mediano_pct": round(outros[len(outros) // 2], 1),
            "uso3d_outros_pico_pct": round(outros[-1], 1)}


def linhas_do_resumo_gpu(g):
    """As linhas que bateria.py e gpu.py mostram. Aceita também o resumo dos arquivos antigos."""
    if "vram_patamar_mb" in g:
        memoria = (f"memória de vídeo: pico {g['vram_pico_mb']} MB, patamar {g['vram_patamar_mb']} MB "
                   f"({g['amostras_patamar']} de {g['amostras']} amostras)")
        uso = f"uso 3D: no patamar {g['uso3d_patamar_pct']}%, pico {g['uso3d_pico_pct']}%"
    else:
        memoria = f"memória de vídeo: pico {g['vram_pico_mb']} MB ({g['amostras']} amostras)"
        uso = f"uso 3D: mediano {g['uso3d_mediano_pct']}%, pico {g['uso3d_pico_pct']}%"
    if "uso3d_outros_mediano_pct" in g:
        uso += (f"; outros programas na placa: mediana {g['uso3d_outros_mediano_pct']}%, "
                f"pico {g['uso3d_outros_pico_pct']}%")
    linhas = [memoria, uso]
    if g["amostras"] < 10:
        linhas.append("poucas amostras: confie no pico; um pico de menos de 2 s pode não ter sido visto")
    return linhas


def gravar_gpu_csv(caminho, amostras, inicio):
    os.makedirs(os.path.dirname(os.path.abspath(caminho)), exist_ok=True)
    with open(caminho, "w", encoding="utf-8", newline="\n") as arquivo:
        arquivo.write("segundo;vram_dedicada_mb;vram_compartilhada_mb;uso_3d_pct;uso_3d_outros_pct\n")
        for instante, d, s, u, o in amostras:
            arquivo.write(f"{instante - inicio:.1f};{d:.1f};{s:.1f};{u:.1f};{o:.1f}\n")


# ---------------------------------------------------------------------------------------------
# Uma captura


def ler_log(caminho):
    custos, excecoes, avisos = [], 0, []
    if not os.path.isfile(caminho):
        return custos, excecoes, ["sem log"]
    with open(caminho, encoding="utf-8", errors="replace") as arquivo:
        for linha in arquivo:
            if "Exception" in linha:
                excecoes += 1
                if len(avisos) < 3:
                    avisos.append(linha.strip()[:160])
            if re.search(r"\bms\b", linha) and re.search(
                    r"Custo |mediano|mediana|ZXINK tempo|\bcusto \d|Moradores: custo", linha):
                custos.append(linha.strip()[:200])
            if "shader" in linha.lower() and ("error" in linha.lower() or "not supported" in linha.lower()):
                if len(avisos) < 6:
                    avisos.append(linha.strip()[:160])
    return custos, excecoes, avisos


def fotografar_pasta(pasta):
    """{nome: data de modificação} do que já está na pasta."""
    retrato = {}
    for nome in os.listdir(pasta):
        try:
            retrato[nome] = os.path.getmtime(os.path.join(pasta, nome))
        except OSError:
            pass
    return retrato


def novos_desde(pasta, antes, inicio):
    """Arquivos que a captura criou ou regravou: nome novo, ou data de modificação a partir do início."""
    novos = []
    for nome in sorted(os.listdir(pasta)):
        try:
            data = os.path.getmtime(os.path.join(pasta, nome))
        except OSError:
            continue
        if nome not in antes or data >= inicio - FOLGA_DO_RELOGIO:
            novos.append(nome)
    return novos


def linha_vazia(tarefa_ou_nome, args, codigo, erro):
    """Linha do resumo de uma captura que não abriu."""
    nome = tarefa_ou_nome["nome"] if isinstance(tarefa_ou_nome, dict) else tarefa_ou_nome
    return {"nome": nome, "codigo": codigo, "imagens": 0, "ok": False, "abriu": False, "erro": erro,
            "quando": agora_iso(), "exe": args.exe, "build": args.build, "janela": args.janela}


def rodar(tarefa, args, rodada):
    """Abre uma captura, espera o jogo fechar e devolve a linha dela no resumo."""
    nome, pasta, log = tarefa["nome"], tarefa["pasta"], tarefa["log"]
    if tarefa["custo"]:
        print(f"{nome}: medida de custo: sozinha (nenhuma outra janela desta bateria abre junto)", flush=True)
    with tranca_de_abertura:  # uma abre por vez, para a contagem de processos valer
        if rodada.desistiu.is_set():
            return linha_vazia(tarefa, args, 3, f"sem vaga: a bateria já tinha desistido ({rodada.motivo})")
        aberto = abrir_com_vaga(tarefa, args, rodada)
    if aberto is None:
        return linha_vazia(tarefa, args, 3, f"sem vaga em {args.espera:g} min de espera da bateria: {rodada.motivo}")
    processo, inicio, antes, lista, meus = aberto
    tarefa["abriu"] = True
    print(f"{nome}: aberto", flush=True)
    parar, amostras, fio = threading.Event(), [], None
    try:
        if args.gpu:
            fio = threading.Thread(target=amostrar_gpu, args=(processo.pid, parar, amostras), daemon=True)
            fio.start()
        try:
            codigo = processo.wait(timeout=args.tempo)
        except subprocess.TimeoutExpired:
            processo.kill()  # só o jogo que este programa abriu
            processo.wait()
            codigo = 124
    finally:
        parar.set()
        if processo.poll() is None:
            processo.kill()
            processo.wait()
        juntas = rodada.fechou(nome)
    duracao = time.time() - inicio
    if fio:
        fio.join(timeout=25)
    amostras = sorted(amostras)
    novos = novos_desde(pasta, antes, inicio)
    imagens = [f for f in novos if f.lower().endswith(IMAGENS)]
    medidas = [f for f in novos if f.lower() in MEDIDAS or f.lower() == f"{nome}.csv".lower()]
    velhas = [f for f in antes if f.lower().endswith(IMAGENS) and f not in novos]
    custos, excecoes, avisos = ler_log(log)
    item = {"nome": nome, "comando": " ".join(tarefa["comando"][1:]), "codigo": codigo,
            "segundos": round(duracao, 1), "imagens": len(imagens),
            "outros": [f for f in novos if f not in imagens and f != os.path.basename(log)],
            "excecoes": excecoes, "custos": custos, "avisos": avisos, "pasta": pasta,
            "ok": codigo == 0 and bool(imagens or medidas), "abriu": True,
            "quando": agora_iso(inicio), "exe": args.exe, "build": args.build, "janela": args.janela}
    if tarefa["custo"]:
        item["sozinha"] = True
    if juntas:
        item["junto_com"] = juntas
    if codigo == 124:
        item["erro"] = (f"estourou o tempo limite de {args.tempo} s e foi fechada pela bateria. Captura longa pede "
                        f"--tempo maior (por exemplo --tempo {args.tempo * 2}); se ela não é longa, o jogo travou: "
                        "veja o log")
    elif codigo == 0 and not imagens and not medidas:
        item["erro"] = "saiu com 0 mas não deixou imagem (nem bench.csv ou custo.csv): não vale como captura"
    if velhas:
        avisos.append(f"{plural(len(velhas), 'imagem', 'imagens')} de outra rodada continuam na pasta "
                      "(esta captura não as regravou)")
    if custos and juntas:
        avisos.append(f"mediu custo com outra janela desta bateria aberta ({', '.join(juntas)}): o número sai "
                      "inflado; repita com --paralelo 1")
    if amostras:
        item["gpu"] = resumir_gpu(amostras)
        gravar_gpu_csv(os.path.join(pasta, f"{nome}-gpu.csv"), amostras, inicio)
    elif args.gpu:
        avisos.append("--gpu: o Windows não devolveu nenhuma amostra para este processo")
    alheios = {"inicio": contar_alheios(lista, meus)}
    if args.gpu or tarefa["custo"] or custos:
        try:
            alheios["fim"] = contar_alheios(processos(args.exe), rodada.pids())
        except Exception:
            alheios["fim"] = None
        vistos = [a for a in alheios.values() if a]
        if any(a["unity"] or a["jogos"] for a in vistos):
            def dizer(a):
                return "não consegui conferir" if a is None else f"{a['unity']} Unity e {a['jogos']} jogo(s)"
            avisos.append(f"outras sessões na máquina: {dizer(alheios['inicio'])} no início, "
                          f"{dizer(alheios['fim'])} no fim. A placa não estava livre: custo e uso 3D valem menos")
        elif alheios["fim"] is None:
            avisos.append("não consegui conferir no fim se havia Unity ou jogo de outra sessão")
    item["alheios"] = alheios
    print(f"{nome}: saída {codigo} em {duracao:.0f} s, {plural(len(imagens), 'imagem', 'imagens')}", flush=True)
    return item


# ---------------------------------------------------------------------------------------------
# Resumo


def juntar_resumo(caminho, cabecalho, itens):
    """Soma esta rodada ao bateria.json: mantém as capturas de outros nomes e troca as de mesmo nome.

    Captura que não chegou a abrir (sem vaga, erro no roteiro) não apaga a linha antiga de mesmo
    nome, porque os arquivos na pasta ainda são os da rodada antiga: a tentativa fica anotada nela.
    Devolve (quantas ficaram de antes, quantas foram trocadas).
    """
    capturas = []
    if os.path.isfile(caminho):
        try:
            with open(caminho, encoding="utf-8") as arquivo:
                antigo = json.load(arquivo)
            if not isinstance(antigo, dict) or not isinstance(antigo.get("capturas"), list):
                raise ValueError("não tem a lista de capturas")
            for velha in antigo["capturas"]:
                if not isinstance(velha, dict) or "nome" not in velha:
                    raise ValueError("captura sem nome")
                for campo in ("exe", "build", "janela"):
                    if campo not in velha and antigo.get(campo) is not None:
                        velha[campo] = antigo[campo]  # cada captura guarda de que executável saiu
                capturas.append(velha)
        except Exception as erro:
            guardado = os.path.splitext(caminho)[0] + time.strftime("-ilegivel-%Y%m%d-%H%M%S.json")
            os.replace(caminho, guardado)
            print(f"aviso: não consegui ler o bateria.json que já estava na pasta ({erro}); "
                  f"ele ficou guardado como {guardado}", flush=True)
            capturas = []
    de_antes, trocadas = len(capturas), 0
    for item in itens:
        indice = next((i for i, c in enumerate(capturas) if str(c["nome"]).lower() == item["nome"].lower()), None)
        if indice is None:
            capturas.append(item)
        elif not item.get("abriu", True):
            capturas[indice]["tentativa_sem_abrir"] = {k: item.get(k) for k in ("quando", "codigo", "erro")}
        else:
            capturas[indice] = item
            trocadas += 1
    provisorio = caminho + ".tmp"
    with open(provisorio, "w", encoding="utf-8") as arquivo:
        json.dump(dict(cabecalho, capturas=capturas), arquivo, ensure_ascii=False, indent=1)
    os.replace(provisorio, caminho)
    return de_antes - trocadas, trocadas


def mostrar_resumo(resumo):
    """Imprime a tabela e devolve True se alguma captura falhou."""
    falhou = False
    print(f"\n{'captura':<26} {'saída':>5} {'tempo':>7} {'imagens':>7} {'exceções':>8}")
    for r in resumo:
        ruim = not r.get("ok", False)
        falhou = falhou or ruim
        print(f"{r['nome']:<26} {r['codigo']:>5} {r.get('segundos', 0):>6.0f}s {r.get('imagens', 0):>7} "
              f"{r.get('excecoes', 0):>8}{'   <-- conferir' if ruim or r.get('excecoes') else ''}")
        if r.get("erro"):
            print(f"    {r['erro']}")
        for linha in r.get("custos", [])[:12]:
            print(f"    {linha}")
        if r.get("gpu"):
            for linha in linhas_do_resumo_gpu(r["gpu"]):
                print(f"    GPU: {linha}")
        for linha in r.get("avisos", []):
            print(f"    ! {linha}")
    return falhou


def aviso_da_janela(janela, ensaio):
    if janela in (JANELA_PADRAO, "nativa"):
        return
    verbo = "a rodada de verdade abriria" if ensaio else "esta rodada abriu"
    print(f"aviso: {verbo} o jogo em {janela}. O Unity grava o tamanho da janela no registro do Windows "
          "(para o Exzel, HKCU\\Software\\Exzel\\Exzel, valores \"Screenmanager Resolution\"), e o jogo do dono "
          f"abriria nesse tamanho. Termine com uma captura em {JANELA_PADRAO} (qualquer uma, sem --janela).",
          flush=True)


def main():
    console_utf8()
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("capturas", nargs="+", help='"nome:bandeiras" (bandeiras vazias = só o -zxshot)')
    ap.add_argument("--saida", required=True, help="pasta da rodada, dentro de Builds/ (relativa à raiz do repositório)")
    ap.add_argument("--exe", default=EXE_PADRAO, help="outro executável (padrão Builds/Windows/Exzel.exe)")
    ap.add_argument("--herois", default="", help="kaya,anahi roda cada captura uma vez com cada herói; a captura "
                    "que já traz -zxheroi roda uma vez só, com o nome dela")
    ap.add_argument("--paralelo", type=int, default=2, choices=(1, 2), help="janelas ao mesmo tempo (padrão 2); "
                    "a captura que mede custo roda sozinha de qualquer jeito")
    ap.add_argument("--tempo", type=int, default=420, help="segundos até fechar uma captura presa (padrão 420)")
    ap.add_argument("--espera", type=float, default=20, help="minutos de espera por vaga na bateria inteira "
                    "(padrão 20, mais que o limite de um comando em primeiro plano: use 3, ou rode em segundo plano)")
    ap.add_argument("--janela", default=JANELA_PADRAO, help='LARGURAxALTURA (padrão 1600x900), ou "nativa" para não fixar')
    ap.add_argument("--gpu", action="store_true", help="amostra memória de vídeo e uso de GPU do jogo (pico e patamar)")
    ap.add_argument("--com-unity", action="store_true", help="captura mesmo com um Unity em batch aberto "
                    "(só com o sim do dono, e nunca para medir custo)")
    ap.add_argument("--ensaio", action="store_true", help="confere os roteiros, mostra os comandos e diz se há vaga "
                    "agora; não abre o jogo e não grava nada")
    args = ap.parse_args()

    args.janela = args.janela.strip().lower()
    if args.janela != "nativa" and not re.fullmatch(r"[1-9]\d{2,4}x[1-9]\d{2,4}", args.janela):
        ap.error(f'--janela precisa ser LARGURAxALTURA (por exemplo 1600x900) ou "nativa"; veio "{args.janela}"')
    if args.tempo <= 0:
        ap.error("--tempo precisa ser maior que zero")
    if args.espera < 0:
        ap.error("--espera não pode ser negativa")
    args.exe = os.path.abspath(da_raiz(args.exe))
    args.saida = os.path.abspath(da_raiz(args.saida))
    if not os.path.isfile(args.exe):
        ap.error(f"executável não encontrado: {args.exe}")
    args.build = data_do_build(args.exe)
    builds = os.path.normcase(os.path.join(RAIZ, "Builds"))
    if not os.path.normcase(args.saida + os.sep).startswith(builds + os.sep):
        print(f"aviso: a pasta de saída ({args.saida}) não fica em {os.path.join(RAIZ, 'Builds')}; "
              "fora dela as capturas podem ir para o git", flush=True)
    print(f"executável: {args.exe}", flush=True)
    if args.build:
        print(f"build de {args.build} (data de {os.path.splitext(os.path.basename(args.exe))[0]}_Data/"
              ", o arquivo mais novo)", flush=True)
    else:
        print("aviso: não achei a pasta _Data ao lado do executável: o bateria.json fica sem a data do build",
              flush=True)

    tarefas = []
    herois = [h.strip() for h in args.herois.split(",") if h.strip()]
    for captura in args.capturas:
        nome, dois_pontos, texto = captura.partition(":")
        if not dois_pontos and nome.strip().startswith("-"):
            ap.error(f'captura sem nome: "{captura}". Escreva "nome:bandeiras"')
        nome = re.sub(r"[^A-Za-z0-9_-]", "-", nome.strip()) or "captura"
        try:
            bandeiras = shlex.split(texto, posix=False) if texto.strip() else []
        except ValueError as erro:
            ap.error(f'não entendi a captura "{captura}": aspas sem fechar ({erro})')
        bandeiras = [b[1:-1] if len(b) > 1 and b[0] == b[-1] and b[0] in "\"'" else b for b in bandeiras]
        if not herois:
            tarefas.append((nome, bandeiras))
        elif "-zxheroi" in bandeiras:
            print(f"{nome}: já traz -zxheroi; roda uma vez só, com o nome dela", flush=True)
            tarefas.append((nome, bandeiras))
        else:
            for heroi in herois:
                tarefas.append((f"{nome}-{heroi}", bandeiras + ["-zxheroi", heroi]))
    nomes = [n.lower() for n, _ in tarefas]
    repetidos = sorted({n for n in nomes if nomes.count(n) > 1})
    if repetidos:
        ap.error(f"nomes repetidos (os arquivos se sobrescreveriam): {', '.join(repetidos)}")

    # Tudo é conferido antes de abrir a primeira janela.
    resumo, prontas = [], []
    for nome, bandeiras in tarefas:
        try:
            prontas.append(preparar(nome, bandeiras, args))
        except ErroDeCaptura as erro:
            resumo.append(linha_vazia(nome, args, 2, str(erro)))
        except Exception as erro:
            resumo.append(linha_vazia(nome, args, 2, f"{type(erro).__name__}: {erro}"))
    ordem = {n: i for i, (n, _) in enumerate(tarefas)}

    if args.ensaio:
        for tarefa in prontas:
            print(" ".join(f'"{c}"' if " " in c else c for c in tarefa["comando"]), flush=True)
            if tarefa["custo"]:
                print(f"{tarefa['nome']}: medida de custo: sozinha (nenhuma outra janela desta bateria abre junto)",
                      flush=True)
            if os.path.isdir(tarefa["pasta"]):
                ja = sum(1 for f in os.listdir(tarefa["pasta"]) if f.lower().endswith(IMAGENS))
                if ja:
                    print(f"{tarefa['nome']}: a pasta já tem {plural(ja, 'imagem', 'imagens')}; a captura regrava "
                          "as de mesmo nome e deixa as outras", flush=True)
            resumo.append({"nome": tarefa["nome"], "codigo": 0, "imagens": 0, "ok": True})
        resumo.sort(key=lambda r: ordem.get(r["nome"], 0))
        print(f"\n{'captura':<26} conferência")
        for r in resumo:
            print(f"{r['nome']:<26} " + ("pronta para rodar" if r["ok"] else f"código 2   <-- conferir\n    {r['erro']}"))
        falhou = any(not r["ok"] for r in resumo)
        livre, motivo = ha_vaga(args.paralelo, args.com_unity, args.exe)
        print(f"\nvaga agora: {'sim' if livre else f'não ({motivo})'}")
        aviso_da_janela(args.janela, True)
        print("ensaio: nada foi aberto nem gravado")
        return 1 if falhou else 0

    rodada = Rodada(args.espera)
    fila, ativos = list(prontas), []

    def fio_da_captura(tarefa):
        try:
            resumo.append(rodar(tarefa, args, rodada))
        except Exception as erro:
            linha = linha_vazia(tarefa, args, 2, f"{type(erro).__name__}: {erro}")
            linha["abriu"] = tarefa.get("abriu", False)  # se o jogo abriu, a pasta já não é a da rodada antiga
            resumo.append(linha)

    while fila or ativos:
        ativos = [(fio, tarefa) for fio, tarefa in ativos if fio.is_alive()]
        if fila:
            proxima = fila[0]
            if proxima["custo"] or any(tarefa["custo"] for _, tarefa in ativos):
                pode = not ativos  # medida de custo: sozinha
            else:
                pode = len(ativos) < args.paralelo
            if pode:
                fio = threading.Thread(target=fio_da_captura, args=(proxima,))
                fio.start()
                ativos.append((fio, fila.pop(0)))
                continue
        time.sleep(0.2)

    for tarefa in prontas:
        if not any(r["nome"] == tarefa["nome"] for r in resumo):
            linha = linha_vazia(tarefa, args, 2, "a captura não devolveu resultado")
            linha["abriu"] = tarefa.get("abriu", False)
            resumo.append(linha)
    resumo.sort(key=lambda r: ordem.get(r["nome"], 0))

    os.makedirs(args.saida, exist_ok=True)
    arquivo_do_resumo = os.path.join(args.saida, "bateria.json")
    cabecalho = {"exe": args.exe, "build": args.build, "janela": args.janela, "quando": agora_iso()}
    de_antes, trocadas = juntar_resumo(arquivo_do_resumo, cabecalho, resumo)

    falhou = mostrar_resumo(resumo)
    print(f"\nresumo em {arquivo_do_resumo}: {plural(len(resumo), 'captura', 'capturas')} desta rodada"
          + (f", {trocadas} no lugar de outra de mesmo nome" if trocadas else "")
          + (f", {de_antes} de antes mantidas" if de_antes else ""))
    if any(r.get("abriu") for r in resumo):
        aviso_da_janela(args.janela, False)
    if any(r["codigo"] == 3 for r in resumo):
        print("sem vaga (saída 3): não force com --com-unity sem o sim do dono. O passo seguinte está em "
              "references/ciclo.md, voltas curtas.")
        return 3
    return 1 if falhou else 0


if __name__ == "__main__":
    sys.exit(main())

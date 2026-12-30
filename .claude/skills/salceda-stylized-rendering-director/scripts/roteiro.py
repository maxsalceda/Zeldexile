"""Roteiro: escreve roteiros de -zxponto para as checagens visuais, com a conta do sol feita.

O -zxponto do jogo fotografa qualquer ponto do vale em qualquer hora e clima, mas pede
coordenadas na mão. Este programa faz a conta: onde pôr a câmera para o herói ficar contra
a luz, como dar a volta da luz no rosto, a que distâncias medir o traço, e a matriz de
mirantes x horas x climas. A gramática do roteiro está em references/bancada.md.

Rode da raiz do repositório. Sem --saida o roteiro sai na tela. Roteiro de uma volta vai em
Builds/vis/<assunto>/<nome>.txt (caminho relativo parte da raiz do repositório), nunca na
pasta roteiros/ da skill: os cinco prontos de lá só se refazem com "prontos".
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py sol --hora 17
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py cds 10,15,108,35
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py matriz --mirantes entrada,bosque --horas 6.2,17.8 --climas Clear,Storm --saida Builds/vis/<assunto>/luz.txt
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py matriz --horas 23 --climas Clear --saida Builds/vis/<assunto>/custo-noite.txt
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py traco --u 477 --v 205 --distancias 5,15,30,50 --saida Builds/vis/<assunto>/traco.txt
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py rosto --hora 11 --saida Builds/vis/<assunto>/rosto-11h.txt
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py contraluz --hora 8 --saida Builds/vis/<assunto>/contraluz-8h.txt
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py cor --horas 17.5,17.8,18 --saida Builds/vis/<assunto>/cor-poente.txt
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py prontos
  python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py prontos --conferir

"prontos" refaz os cinco roteiros de <skill>/roteiros com os parâmetros padrão de matriz,
traco, rosto, contraluz e cor; "prontos --conferir" só diz se os arquivos de lá estão iguais
ao que o programa gera hoje (saída 1 se algum estiver diferente).

Nomes das fotos (o jogo salva <nome da captura>-<nome da foto>.png):
  matriz     <mirante>-<clima>-<hhmm>      clima: limpo, nublado, chuva, tempestade
  traco      traco-<NN>m                   distância em metros (2,5 m vira traco-02_5m)
  rosto      rosto-<NNN>                   ângulo entre a frente do rosto e o sol
  contraluz  contraluz-<plano>-<pose>      planos perto, 5m e ceu; poses frente, tres-quartos, costas, controle
  cor        cor-<clima>-<hhmm> (vista fixa) e cor-<clima>-<hhmm>-jogo (câmera do jogo)
Custo: matriz e traco trazem a ordem "medir" por padrão (--sem-medir tira). A matriz mede cada
mirante na primeira hora da lista, com o nome da foto; o traco mede na última distância.
rosto, contraluz e cor não medem custo.

Convenções do jogo (conferidas em PlacesCapture.cs, PlayerMotor.StandAt e AtmosphereController.Apply):
  u = metros para leste, v = metros para norte, do canto sudoeste do vale (0 a 1000)
  alt "~2" = 2 m acima do chão daquele ponto; sem til = metros acima do nível do lago
  rumo = 0 norte, 90 leste, sentido horário (é o giro do motor, NÃO o H das cds do dono)
  sol: nasce às 6 h a 120 graus (lés-sudeste), passa pelo zênite ao meio-dia e se põe às
  18 h a 300 graus (oés-noroeste); a altura sobe 15 graus por hora. A luz direta do jogo
  nunca fica abaixo de 9 graus e perde força com o sol abaixo de ~10 graus: para sombra e
  contraluz nítidas use de 6,8 a 17,2 h.
  relógio: anda durante a captura, 1 minuto de jogo por segundo (espera, foto, jogo e medir
  adiantam a hora), e a ordem "foto" só reaplica a hora quando ela é outra. Por isso o programa
  põe "tempo <Clima>" depois de cada "medir" da matriz e antes de cada foto que repete a hora
  da anterior: a ordem "tempo" faz a próxima foto reaplicar a hora.
  listas (--horas, --distancias): separadas por vírgula, em ordem crescente, decimal com ponto.
  "--horas 6,2" e "--horas 6,8" são recusados: a vírgula separa horas, não é decimal.
  "--horas 6,18" são duas horas (6 h e 18 h) e passam, com um aviso. A última hora é 23.99.
"""
import argparse
import json
import math
import os
import re
import sys

from _comum import RAIZ, SKILL, console_utf8, da_raiz

REGIAO = os.path.join(RAIZ, "Zeldexile", "Assets", "Zeldexile", "Resources", "World", "Regions",
                      "vale_inicial.json")
PASTA_DOS_PRONTOS = os.path.join(SKILL, "roteiros")
PRONTOS = (("matriz-luz-clima.txt", "matriz"), ("traco-por-distancia.txt", "traco"),
           ("rosto-volta-da-luz.txt", "rosto"), ("cabelo-contraluz.txt", "contraluz"),
           ("cor-heroi-no-mundo.txt", "cor"))


def prog(nome):
    """Começo de um comando da skill, completo a partir da raiz do repositório."""
    return f"python .claude/skills/salceda-stylized-rendering-director/scripts/{nome}.py"


NOME_CLIMA = {"Clear": "limpo", "Cloudy": "nublado", "Rain": "chuva", "Storm": "tempestade"}
# Cópia dos mirantes e do rumo de nascimento do JSON da região, usada só se o arquivo não for achado.
MIRANTES_RESERVA = [
    ("entrada", 500, 104, 2.4, -12, 4, 58), ("vale_amplo", 492, 772, 6, 150, 9, 60),
    ("pomar_lago", 600, 214, 2.2, 50, 3, 58), ("ponte_riacho", 462, 556, 2.6, 125, 6, 56),
    ("bosque", 164, 520, 2.0, 15, 3, 58), ("margem_rasa", 742, 268, 1.8, 20, 2, 58),
    ("mirante", 506, 884, 2.2, 150, 12, 60), ("borda", 960, 610, 2.2, 85, 4, 58),
    ("cachoeira", 312, 760, 1.8, -20, 6, 56), ("peninsula", 700, 600, 2.0, 90, 3, 58),
    ("arvore_ancia", 404, 410, 2.2, -33, -20, 62),
]
NASCIMENTO_RESERVA = -12.0
PONTO_PADRAO = (503.0, 116.0)
# A câmera do plano "ceu" não desce disto, em metros acima do chão. Valor escolhido sem foto:
# falta ver no jogo se o capim tapa a lente nessa altura.
OLHO_MINIMO = 0.3
_regiao_lida = {}


def falha(mensagem):
    """Erro de uso: uma linha, sem pilha, saída 2."""
    print(f"roteiro.py: {mensagem}", file=sys.stderr)
    sys.exit(2)


def n(valor):
    """Número com ponto decimal e sem zeros sobrando (o roteiro não aceita vírgula)."""
    texto = f"{valor:.2f}".rstrip("0").rstrip(".")
    return "0" if texto in ("-0", "") else texto


def quantos(numero_de, coisa):
    return f"{numero_de} {coisa}" + ("" if numero_de == 1 else "s")


def hora_nome(hora):
    """6.2 -> "0612". Arredonda para o minuto inteiro, sem passar de 59."""
    minutos = int(round(hora * 60.0)) % 1440
    return f"{minutos // 60:02d}{minutos % 60:02d}"


def nome_da_distancia(metros):
    """3 -> "03m"; 2.5 -> "02_5m" (duas distâncias que arredondam igual não podem dividir o nome)."""
    if abs(metros - round(metros)) < 1e-9:
        return f"{int(round(metros)):02d}m"
    return f"{metros:05.2f}".rstrip("0").replace(".", "_") + "m"


def numero(texto):
    """Número de uma opção. Explica a vírgula decimal, que o argparse só chamaria de inválida."""
    if "," in texto:
        raise argparse.ArgumentTypeError(f"'{texto}': o decimal é com ponto ({texto.replace(',', '.')})")
    try:
        valor = float(texto)
    except ValueError:
        raise argparse.ArgumentTypeError(f"'{texto}' não é número")
    if not math.isfinite(valor):
        raise argparse.ArgumentTypeError(f"'{texto}' não é número")
    return valor


def uma_hora(texto):
    valor = numero(texto)
    if not 0.0 <= round(valor, 2) < 24.0:
        raise argparse.ArgumentTypeError(f"hora {texto} fora da faixa (de 0 até antes de 24; a última hora é 23.99)")
    return valor


def positivo(texto):
    """Distância, altura ou campo de visão: zero ou negativo não dá conta nenhuma."""
    valor = numero(texto)
    if valor <= 0.0:
        raise argparse.ArgumentTypeError(f"'{texto}' precisa ser maior que zero")
    return valor


def campo(texto):
    valor = positivo(texto)
    if valor >= 180.0:
        raise argparse.ArgumentTypeError(f"campo de visão {texto} fora de 0 a 180 graus")
    return valor


def lista(texto, opcao, exemplo, minimo, maximo=None):
    """Lista separada por vírgula, em ordem crescente, decimal com ponto.

    A vírgula separa os valores, então "6,2" são 6 e 2, não seis horas e doze minutos. A ordem
    crescente é o que denuncia a vírgula decimal: "6,2" e "17,8" descem e são recusados com a explicação.
    Devolve os textos e os números, com as duas casas que o roteiro escreve.
    """
    itens = [parte.strip() for parte in texto.split(",")]
    try:
        valores = [round(float(item), 2) for item in itens]
    except ValueError:
        falha(f"{opcao} {texto}: não entendi. Separe com vírgula e use ponto no decimal, como em {exemplo}")
    for item, valor in zip(itens, valores):
        if not math.isfinite(valor) or valor < minimo or (maximo is not None and valor >= maximo):
            faixa = (f"de {minimo:g} até antes de {maximo:g}; o maior valor aceito é {maximo - 0.01:g}"
                     if maximo is not None else f"a partir de {minimo:g}")
            falha(f"{opcao} {texto}: {item} está fora da faixa ({faixa}). Decimal é com ponto, como em {exemplo}")
    for i in range(1, len(itens)):
        if valores[i] <= valores[i - 1]:
            anterior, atual = itens[i - 1], itens[i]
            junto = (f" Se \"{anterior},{atual}\" era um número só, escreva {anterior}.{atual}."
                     if anterior.isdigit() and atual.isdigit() else "")
            falha(f"{opcao} {texto}: {atual} vem depois de {anterior}. A lista vai em ordem crescente, separada "
                  f"por vírgula, e o decimal é com ponto.{junto} Exemplo: {exemplo}")
    return itens, valores


def ler_horas(texto):
    """Horas de --horas.

    "6,8" sobe e passa pela ordem, mas é o desenho exato da vírgula decimal (uma casa): é recusado.
    "6,18" e "10,23" são duas horas de uso comum (aurora e poente, dia e noite): passam com o aviso.
    """
    itens, horas = lista(texto, "--horas", "6.2,10,17.8", 0.0, 24.0)
    inteiro = [item.isdigit() for item in itens]
    if len(itens) == 2 and all(inteiro) and len(itens[1]) == 1:
        falha(f"--horas {texto}: não dá para saber se são duas horas ({itens[0]} h e {itens[1]} h) ou uma hora com "
              f"vírgula decimal. O decimal é com ponto: escreva {itens[0]}.{itens[1]} para uma hora, ou "
              f"{itens[0]}.0,{itens[1]}.0 para as duas.")
    vizinhos = [f"{itens[i]},{itens[i + 1]}" for i in range(len(itens) - 1) if inteiro[i] and inteiro[i + 1]]
    if vizinhos:
        print(f"aviso: --horas {texto} lido como {len(horas)} horas ({', '.join(item + ' h' for item in itens)}). "
              f"O decimal é com ponto: se \"{vizinhos[0]}\" era uma hora só, escreva {vizinhos[0].replace(',', '.')}",
              file=sys.stderr)
    return horas


def ler_climas(texto):
    climas = [parte.strip() for parte in texto.split(",")]
    for clima in climas:
        if clima not in NOME_CLIMA:
            falha(f"clima desconhecido: {clima or '(vazio)'}. Use Clear, Cloudy, Rain ou Storm, separados por vírgula.")
    return climas


def sol(hora):
    """Azimute (graus, 0 norte, horário) e altura (graus) do sol, e se é dia."""
    ciclo = ((hora - 6.0) / 24.0) % 1.0
    angulo = ciclo * 360.0
    if angulo <= 180.0:
        altura = angulo if angulo <= 90.0 else 180.0 - angulo
        return (120.0 if angulo <= 90.0 else 300.0), altura, True
    return (120.0 if angulo > 270.0 else 300.0), -(angulo - 180.0 if angulo <= 270.0 else 360.0 - angulo), False


def passo(rumo, distancia):
    """Deslocamento (du, dv) de `distancia` metros no rumo dado."""
    r = math.radians(rumo)
    return math.sin(r) * distancia, math.cos(r) * distancia


def regiao_do_heroi(distancia, fov, alvo, altura_heroi=1.78, meia_largura=0.42, formato=16 / 9):
    """Caixa aproximada do herói no quadro (frações), para --regiao de paleta.py, contorno.py e comparar.py."""
    meia = distancia * math.tan(math.radians(fov) / 2.0)
    topo = 0.5 - (altura_heroi + 0.06 - alvo) / (2.0 * meia)
    pe = 0.5 + (alvo + 0.04) / (2.0 * meia)
    lado = meia_largura / (2.0 * meia * formato)
    limita = lambda v: max(0.0, min(1.0, v))
    return f"{limita(0.5 - lado):.3f},{limita(topo):.3f},{limita(0.5 + lado):.3f},{limita(pe):.3f}"


def caixa_no_centro(distancia, fov, meia_largura, meia_altura, formato=16 / 9):
    """Caixa em volta do alvo da câmera (o meio do quadro), dada em metros no plano do alvo."""
    meia = distancia * math.tan(math.radians(fov) / 2.0)
    lado = min(0.5, meia_largura / (2.0 * meia * formato))
    alto = min(0.5, meia_altura / (2.0 * meia))
    return f"{0.5 - lado:.2f},{0.5 - alto:.2f},{0.5 + lado:.2f},{0.5 + alto:.2f}"


def regiao():
    """Mirantes e rumo de nascimento do JSON da região (lido uma vez)."""
    if not _regiao_lida:
        try:
            with open(REGIAO, encoding="utf-8") as arquivo:
                dados = json.load(arquivo)
            _regiao_lida["mirantes"] = [(s["id"], s["u"], s["v"], s["above"], s["yaw"], s["pitch"], s["fov"])
                                        for s in dados["shots"]]
            _regiao_lida["nascimento"] = float(dados["spawn"]["yaw"])
        except Exception as erro:
            print(f"aviso: não li {REGIAO} ({erro}); usando a cópia interna dos mirantes", file=sys.stderr)
            _regiao_lida["mirantes"] = MIRANTES_RESERVA
            _regiao_lida["nascimento"] = NASCIMENTO_RESERVA
    return _regiao_lida


class Roteiro:
    """As ordens de um roteiro, na sequência em que o jogo as lê.

    Guarda a hora que o jogo aplicou por último: a ordem `foto` só chama o céu de novo quando a
    hora é outra (PlacesCapture.cs), e o relógio anda durante a captura. Uma foto com a mesma
    hora da anterior sairia alguns minutos adiantada; `tempo <Clima>` antes dela zera a hora
    guardada pelo jogo e a foto reaplica a hora do nome.
    """

    def __init__(self):
        self.linhas = []
        self.clima = "Clear"  # o clima com que o jogo começa o roteiro
        self.hora_no_jogo = None

    def ordem(self, linha=""):
        self.linhas.append(linha)

    def tempo(self, clima=None):
        self.clima = clima or self.clima
        self.hora_no_jogo = None
        self.linhas.append(f"tempo {self.clima}")

    def foto(self, nome, hora, olho, alvo, fov, comentarios=()):
        if n(hora) == self.hora_no_jogo:
            self.tempo()
        self.linhas += [f"# {c}" for c in comentarios]
        self.linhas.append(f"foto {nome} {n(hora)} {n(olho[0])} {olho[1]} {n(olho[2])} "
                           f"{n(alvo[0])} {alvo[1]} {n(alvo[2])} {n(fov)}")
        self.hora_no_jogo = n(hora)


def cabecalho(args, titulo, notas):
    """Comentários do começo do arquivo: o que é, como foi gerado e como ler."""
    if getattr(args, "pronto", False):
        origem = ["Roteiro pronto da skill salceda-stylized-rendering-director, gerado por \"roteiro.py prontos\".",
                  "Não edite à mão: mude scripts/roteiro.py e refaça. Para outro ponto, hora ou clima, gere um novo:",
                  f"{prog('roteiro')} {args.comando} ... --saida Builds/vis/<assunto>/<nome>.txt"]
    else:
        origem = [f"Gerado por \"{args.origem}\" (skill salceda-stylized-rendering-director)."]
    fim = ["Uma ordem por linha, separada por espaço, número com ponto. Gramática: references/bancada.md, seção 4.",
           "O relógio do jogo anda durante a captura (1 minuto de jogo por segundo): a linha \"tempo\" antes de uma",
           "foto faz o jogo reaplicar a hora do nome.",
           "Os comandos citados rodam da raiz do repositório."]
    return [f"# {linha}" for linha in [titulo] + origem + notas + fim] + [""]


def cmd_sol(args):
    az, alt, dia = sol(args.hora)
    astro = "sol" if dia else "sol abaixo do horizonte (a luz direta é a da lua, do lado oposto)"
    print(f"{args.hora:g} h: {astro}, azimute {az:g} graus, altura {alt:.1f} graus")
    if dia:
        du, dv = passo(az + 180.0, 1.0)
        print(f"contraluz: câmera a (u {du:+.3f}, v {dv:+.3f}) x distância do herói, olhando para ele;")
        print(f"herói de frente para a câmera = rumo {(az + 180.0) % 360:g}; de costas = rumo {az:g}")
        if alt < 10.0:
            print("aviso: sol abaixo de 10 graus, a luz direta já está fraca; prefira de 6,8 a 17,2 h")
    return None


def cmd_cds(args):
    """Aceita o que o jogo aceita (Cds.TryParse): "x,y", "x,y,z" ou "x,y,z,h", com vírgula ou espaço."""
    texto = re.sub(r"^\s*vec(?:tor)?[234]?\s*\(", "", " ".join(args.valores), flags=re.IGNORECASE)
    partes = [p for p in re.split(r"[,;\s]+", texto.strip().rstrip(")").strip()) if p]
    if not 2 <= len(partes) <= 4 or not all(re.fullmatch(r"[+-]?(\d+(\.\d*)?|\.\d+)", p) for p in partes):
        falha(f"cds {' '.join(args.valores)}: escreva X Y, X Y Z ou X Y Z H, com vírgula ou espaço entre os "
              "números e ponto no decimal. Exemplo: cds 10,15,108,35")
    valores = [float(p) for p in partes]
    x, y = valores[0], valores[1]
    u, v = x + 480.0, y + 540.0
    tem_z, tem_h = len(valores) > 2, len(valores) > 3
    rumo = (360.0 - valores[3]) % 360.0 if tem_h else 0.0
    saida = f"cds {', '.join(f'{valor:g}' for valor in valores)}  ->  u {n(u)}"
    saida += f"  alt {n(valores[2] - 92.8084)}  v {n(v)}" if tem_z else f"  v {n(v)}"
    saida += f"  rumo {n(rumo)}" if tem_h else ""
    print(saida)
    if not tem_z:
        print("sem Z: no roteiro, apoie o ponto no chão com til (\"~0\" é o chão, \"~1.5\" é 1,5 m acima dele)")
    print(f"herói no chão desse ponto:  heroi {n(u)} ~0 {n(v)} {n(rumo)}"
          + ("" if tem_h else "   (sem H: rumo 0, norte; troque se precisar)"))
    if not (0.0 <= u <= 1000.0 and 0.0 <= v <= 1000.0):
        print("aviso: fora do vale (u e v vão de 0 a 1000); o -zxponto só fotografa o Vale dos Pomares")
    return None


def cmd_matriz(args):
    todos = regiao()["mirantes"]
    pedidos = [m.strip() for m in args.mirantes.split(",")] if args.mirantes else [m[0] for m in todos]
    escolhidos = [m for p in pedidos for m in todos if m[0] == p]
    faltam = [p for p in pedidos if p not in [m[0] for m in todos]]
    if faltam:
        falha(f"mirante desconhecido: {', '.join(faltam)}. Existem: {', '.join(m[0] for m in todos)}")
    horas = ler_horas(args.horas)
    climas = ler_climas(args.climas)
    medir = not args.sem_medir
    notas = [
        f"{quantos(len(escolhidos), 'mirante')} x {quantos(len(horas), 'hora')} ({', '.join(n(h) for h in horas)}) x "
        f"{quantos(len(climas), 'clima')} ({', '.join(climas)}) = {quantos(len(escolhidos) * len(horas) * len(climas), 'foto')}.",
        "Arquivos: <nome>-<mirante>-<clima>-<hhmm>.png. Rode o mesmo roteiro antes e depois da mudança.",
        "Os mirantes são os 'shots' de vale_inicial.json; o alvo fica 40 m à frente. O til do alvo segue o chão do",
        "ponto do alvo: em terreno inclinado a inclinação da câmera não é a do mirante, e nem o enquadramento nem",
        "o custo são os do -zxbench ou do -zxvistas. Compare matriz com matriz.",
    ]
    if medir:
        notas += [
            f"Custo: a ordem \"medir\" vem só na primeira hora da lista ({n(horas[0])} h), uma por mirante em cada clima;",
            "no log sai \"Custo <mirante>-<clima>-<hhmm>: X ms\". Para medir em outra hora ou clima, gere outro roteiro",
            "com essa hora primeiro:",
            f"{prog('roteiro')} matriz --horas 23 --climas Clear --saida Builds/vis/<assunto>/<nome>.txt",
        ]
    r = Roteiro()
    for clima in climas:
        r.tempo(clima)
        for hora in horas:
            for ident, u, v, acima, yaw, pitch, fov in escolhidos:
                du, dv = passo(yaw, 40.0)
                alvo_alt = acima - 40.0 * math.tan(math.radians(pitch))
                nome = f"{ident}-{NOME_CLIMA[clima]}-{hora_nome(hora)}"
                r.foto(nome, hora, (u, f"~{n(acima)}", v), (u + du, f"~{n(alvo_alt)}", v + dv), fov)
                if medir and hora == horas[0]:
                    # O medir roda 2 s em tempo real e adianta o relógio: sem o tempo, a foto seguinte
                    # da mesma hora sairia com o sol de minutos depois.
                    r.ordem(f"medir {nome}")
                    r.tempo()
        r.ordem()
    return cabecalho(args, "Matriz de luz e clima: os mesmos mirantes em várias horas e climas (C6, C5, C9).",
                     notas) + r.linhas


def cmd_traco(args):
    _, distancias = lista(args.distancias, "--distancias", "3,8,15,25,40", 0.5)
    medir = not args.sem_medir
    notas = [
        f"Herói em u {n(args.u)}, v {n(args.v)}, rumo {n(args.rumo)}; hora {n(args.hora)}; campo de visão "
        f"{n(args.fov)} (o do jogo é 60).",
        "Meça cada foto com contorno.py na caixa sugerida. O traço deve continuar legível de longe sem engrossar",
        "a ponto de virar borrão; compare herói x herói e antes x depois, não leia o número como régua.",
        "A mesma caixa serve ao antes e depois só do herói: a 15 m ou mais ele é pequeno demais para mover a",
        "medida do quadro inteiro. O comando comparar.py de cada foto, abaixo, já traz a caixa.",
    ]
    if (args.u, args.v) == PONTO_PADRAO and args.rumo == 0.0:
        notas += [
            "Neste ponto há um poste de lampião atrás do herói. Ele entra na caixa de 8 m em diante (a 3 m, só a",
            "ponta e a lanterna, ao lado da cabeça) e conta como traço. É igual no antes e no depois: compare a",
            "diferença entre os dois, não o valor. Visto nas fotos de Builds/vis/base em 23/12/2026.",
        ]
    notas.append("Se árvore, pedra ou poste tapar o herói ou entrar na caixa, gere outro roteiro com --u, --v ou --rumo.")
    if medir:
        notas.append(f"A última ordem mede o custo do quadro na vista de {n(distancias[-1])} m "
                     f"(no log: \"Custo traco-{nome_da_distancia(distancias[-1])}: X ms\"). --sem-medir tira.")
    r = Roteiro()
    r.ordem(f"heroi {n(args.u)} ~0 {n(args.v)} {n(args.rumo)}")
    r.ordem("espera 1")
    for d in distancias:
        du, dv = passo(args.rumo, d)
        olho_alt = 1.4 + min(1.2, d * 0.03)
        nome = f"traco-{nome_da_distancia(d)}"
        caixa = regiao_do_heroi(d, args.fov, 1.0)
        r.foto(nome, args.hora, (args.u + du, f"~{n(olho_alt)}", args.v + dv), (args.u, "~1", args.v), args.fov,
               comentarios=(f"{prog('contorno')} --regiao heroi={caixa} <nome>-{nome}.png",
                            f"{prog('comparar')} --regiao {caixa} --filtro {nome} --antes <antes> --depois <depois> "
                            "--saida <pasta>"))
    if medir:
        r.ordem(f"medir traco-{nome_da_distancia(distancias[-1])}")
    return cabecalho(args, "Traço por distância: o herói parado, a câmera recuando na frente dele (C2).",
                     notas) + r.linhas


def cmd_rosto(args):
    if not 2 <= args.voltas <= 72:
        falha(f"--voltas {args.voltas}: use de 2 a 72 posições (o padrão, 8, dá uma foto a cada 45 graus)")
    az, alt, dia = sol(args.hora)
    if not dia or alt < 10.0:
        print(f"aviso: às {args.hora:g} h o sol está a {alt:.1f} graus; a passagem de luz para sombra fica fraca",
              file=sys.stderr)
    caixa = caixa_no_centro(args.dist, args.fov, 0.066, 0.106)
    recorte = caixa_no_centro(args.dist, args.fov, 0.132, 0.201)
    notas = [
        f"Hora {n(args.hora)}: sol a {az:g} graus de azimute e {alt:.0f} graus de altura. O sol fica parado; quem gira é o rosto.",
        "No nome, o número é o ângulo entre a frente do rosto e o sol: 000 = sol de frente, 090 = de lado, 180 = por trás.",
        "Olhe a linha entre luz e sombra: ela deve atravessar o rosto de forma limpa, sem serrilhar, sem ilhas",
        "soltas no nariz e na boca, e sem pular de um quadro para o vizinho. Rode também com -zxheroi anahi.",
        "Cor da luz e da sombra da pele:",
        f"{prog('paleta')} --regiao rosto={caixa} <foto>",
        "Antes e depois só do rosto:",
        f"{prog('comparar')} --regiao {caixa} --antes <pasta antes> --depois <pasta depois> --saida <pasta>",
        "(a caixa é uma só para os dois heróis e pega franja, mais na Anahí: ajuste olhando)",
        "Folha de perto:",
        f"{prog('folha')} --recorte {recorte} --colunas 8 --saida Builds/vis/<assunto>/folha-rosto.jpg <pasta das fotos>",
    ]
    if (args.dist, args.fov, args.altura) == (1.5, 20.0, 1.5):
        notas += [
            "As fotos rosto-* de Builds/vis/base (23/12/2026) são de um enquadramento anterior deste roteiro, com o",
            "rosto maior e mais baixo no quadro: a caixa não vale nelas. As de Builds/vis/base-3 usam este.",
        ]
    r = Roteiro()
    for k in range(args.voltas):
        relativo = 360.0 * k / args.voltas
        rumo = (az + relativo) % 360.0
        du, dv = passo(rumo, args.dist)
        r.ordem(f"heroi {n(args.u)} ~0 {n(args.v)} {n(rumo)}")
        r.ordem("espera 0.5")
        r.foto(f"rosto-{int(round(relativo)):03d}", args.hora,
               (args.u + du, f"~{n(args.altura + 0.02)}", args.v + dv), (args.u, f"~{n(args.altura)}", args.v), args.fov)
    return cabecalho(args, "Volta da luz no rosto: o herói gira no lugar e a câmera fica sempre na frente do rosto (C3).",
                     notas) + r.linhas


def cmd_contraluz(args):
    az, alt, dia = sol(args.hora)
    if not dia:
        falha(f"às {args.hora:g} h não há sol; escolha uma hora entre 6,8 e 17,2")
    if alt < 10.0:
        print(f"aviso: às {args.hora:g} h o sol está a {alt:.1f} graus e a luz direta já está fraca; "
              "contraluz nítida pede de 6,8 a 10 h ou de 14 a 17,2 h", file=sys.stderr)
    elif alt > 60.0:
        print(f"aviso: às {args.hora:g} h o sol está a {alt:.1f} graus: a luz vem de cima, não de trás; "
              "contraluz nítida pede de 6,8 a 10 h ou de 14 a 17,2 h", file=sys.stderr)
    contra = (az + 180.0) % 360.0
    plano_longe = f"{int(round(args.longe))}m"
    # Plano "ceu": a câmera desce até a linha que vai dela à cabeça apontar para o sol.
    olho_ceu = max(OLHO_MINIMO, args.altura - args.perto * math.tan(math.radians(alt)))
    sobe = math.degrees(math.atan2(args.altura - olho_ceu, args.perto))
    if abs(sobe - alt) <= 1.0:
        onde_sol = "com o sol atrás dela"
    else:
        onde_sol = (f"com o sol {alt - sobe:.0f} graus acima dela (a câmera não desce de {n(OLHO_MINIMO)} m do chão: "
                    "o sol só fica atrás da cabeça com ele mais baixo)")
    notas = [
        f"Hora {n(args.hora)}: sol a {az:g} graus de azimute e {alt:.0f} graus de altura.",
        "Poses: frente = rosto para a câmera (rosto na sombra, cabelo recortado pela luz); tres-quartos = meio de",
        "lado; costas = nuca para a câmera; controle = o mesmo enquadramento do outro lado, com o sol de frente.",
        f"Plano perto: a {n(args.perto)} m, câmera na altura da cabeça. O fundo é o que estiver atrás do herói, não o céu.",
        f"Plano {plano_longe}: corpo inteiro a {n(args.longe)} m, campo de visão 60. Não é a câmera do jogo.",
        f"Plano ceu: a {n(args.perto)} m, câmera a {n(olho_ceu)} m do chão olhando {sobe:.0f} graus para cima, para a cabeça",
        f"ficar contra o céu, {onde_sol}.",
        "O plano ceu é novo, de 23/12/2026, e ainda não foi fotografado: confira o enquadramento na primeira rodada",
        "(o capim pode tapar a lente; serra, árvore ou casa podem aparecer atrás da cabeça).",
        "Procure: o cabelo vira mancha chapada sem leitura de mecha? o brilho do cabelo acompanha a luz ou fica",
        "colado na câmera? Só as fotos ceu respondem se o contorno da cabeça some contra o céu. Rode com os dois heróis.",
        "São fotos paradas. Contraluz em movimento ainda não tem captura: -zxcabelo, -zxrosto e -zxkaya prendem a",
        "luz à lente e não servem para isto.",
    ]
    if (args.u, args.v, args.hora, args.perto, args.longe, args.altura) == PONTO_PADRAO + (17.0, 1.9, 5.35, 1.55):
        notas += [
            "Medida: compare a faixa y05 / y50 / y95 do cabelo entre a contraluz e o controle, com",
            f"{prog('paleta')} --regiao cabelo=<caixa> --regiao fundo=0.35,0.356,0.4125,0.467 <foto>",
            "Caixas do cabelo marcadas nas fotos de Builds/vis/base (23/12/2026), só no plano perto; confira olhando:",
            "  Kaya:  perto-costas 0.45,0.322,0.55,0.533 | perto-frente 0.4625,0.32,0.55,0.40 | perto-controle 0.4625,0.31,0.5625,0.40",
            "  Anahí: perto-costas 0.45,0.378,0.5375,0.711 | perto-frente 0.4625,0.361,0.55,0.444 | perto-controle 0.456,0.35,0.5625,0.439",
            f"Em perto-tres-quartos e nos planos {plano_longe} e ceu, marque a caixa olhando a foto.",
            "Em Builds/vis/base e base-2 as fotos têm os nomes antigos: o plano 5m se chama contraluz-jogo-<pose>, não",
            "existe plano ceu e a hora não era reaplicada a cada foto. O plano perto tem o mesmo nome e enquadramento.",
        ]
    else:
        notas += [
            "Medida: compare a faixa y05 / y50 / y95 do cabelo entre a contraluz e o controle, com",
            f"{prog('paleta')} --regiao cabelo=<caixa> --regiao fundo=<caixa> <foto>",
            "As caixas do roteiro pronto só valem no ponto, na hora e nas distâncias padrão: aqui, marque as duas",
            "olhando a foto.",
        ]
    poses = [("frente", contra), ("tres-quartos", (contra + 45.0) % 360.0), ("costas", az)]
    planos = [("perto", args.perto, 26.0, args.altura, args.altura + 0.05),
              (plano_longe, args.longe, 60.0, 1.1, 1.15),
              ("ceu", args.perto, 26.0, args.altura, olho_ceu)]
    r = Roteiro()
    for plano, dist, fov, alvo, olho in planos:
        for pose, rumo, lado in [(p, rumo, contra) for p, rumo in poses] + [("controle", az, az)]:
            du, dv = passo(lado, dist)
            r.ordem(f"heroi {n(args.u)} ~0 {n(args.v)} {n(rumo)}")
            r.ordem("espera 0.5")
            r.foto(f"contraluz-{plano}-{pose}", args.hora, (args.u + du, f"~{n(olho)}", args.v + dv),
                   (args.u, f"~{n(alvo)}", args.v), fov)
        r.ordem()
    return cabecalho(args, "Cabelo contra a luz: sol atrás do herói, visto do lado oposto ao sol (C4).",
                     notas) + r.linhas


def cmd_cor(args):
    horas = ler_horas(args.horas)
    climas = ler_climas(args.climas)
    caixa = regiao_do_heroi(args.dist, args.fov, 1.0)
    nascimento = regiao()["nascimento"]
    desvio = abs((args.rumo - nascimento + 180.0) % 360.0 - 180.0)
    notas = [
        f"Herói em u {n(args.u)}, v {n(args.v)}, rumo {n(args.rumo)}; câmera a {n(args.dist)} m, meio de lado (vista fixa).",
        "Cada situação tem duas fotos: <nome>-cor-<clima>-<hhmm>.png (vista fixa) e <nome>-cor-<clima>-<hhmm>-jogo.png.",
        f"A foto '-jogo' usa a câmera do jogo na órbita em que ela nasceu (rumo {n(nascimento)}, o do ponto de nascimento),",
        f"não atrás do herói: com o herói no rumo {n(args.rumo)} ela fica a {desvio:.0f} graus de estar atrás dele. Ela sai",
        "a cerca de 2 minutos de jogo da hora do nome (90 quadros depois da vista fixa): a ordem \"jogo\" não reaplica a hora.",
        "A caixa do herói vale só para a vista fixa:",
        f"{prog('paleta')} --regiao heroi={caixa} --regiao mundo=0,0.35,1,1 <nome>-cor-<clima>-<hhmm>.png",
        f"{prog('comparar')} --regiao {caixa} --antes <antes>/<foto> --depois <depois>/<foto> --saida <pasta>",
        "(arquivo por arquivo: numa pasta inteira a caixa cairia também nas fotos '-jogo').",
    ]
    if (args.u, args.v) == PONTO_PADRAO and args.rumo == 0.0:
        notas += [
            "Nas fotos '-jogo' o herói fica à esquerda do centro e essa caixa cai no capim. Nelas use",
            "heroi=0.41,0.50,0.47,0.78, a caixa que enquadra o herói nas fotos '-jogo' de Builds/vis/base (23/12/2026),",
            "e confira olhando: a câmera do jogo pode ter saído em outro lugar.",
        ]
    else:
        notas.append("Nas fotos '-jogo' o herói não fica no meio do quadro: marque a caixa olhando a foto.")
    notas += [
        "Compare a sombra do herói com a do mundo (matiz e saturação) em cada hora: se o mundo esfria",
        "e o herói não, ele parece colado na cena.",
    ]
    lado = (args.rumo + 30.0) % 360.0
    du, dv = passo(lado, args.dist)
    r = Roteiro()
    for clima in climas:
        r.tempo(clima)
        for hora in horas:
            marca = f"{NOME_CLIMA[clima]}-{hora_nome(hora)}"
            r.ordem(f"heroi {n(args.u)} ~0 {n(args.v)} {n(args.rumo)}")
            r.ordem("espera 0.5")
            r.foto(f"cor-{marca}", hora, (args.u + du, "~1.5", args.v + dv), (args.u, "~1", args.v), args.fov)
            r.ordem(f"jogo cor-{marca}-jogo")
        r.ordem()
    return cabecalho(args, "Cor do herói no mundo: a mesma vista em várias horas e climas (C5).", notas) + r.linhas


def montar(linhas):
    """Texto final do roteiro. Recusa nome repetido: a segunda foto apagaria a primeira."""
    for ordens, o_que in ((("foto", "jogo", "rocha"), "foto"), (("medir",), "medida")):
        nomes = [l.split()[1] for l in linhas if l.split() and l.split()[0] in ordens]
        repetidos = sorted({nome for nome in nomes if nomes.count(nome) > 1})
        if repetidos:
            falha(f"nome de {o_que} repetido ({', '.join(repetidos[:6])}): a segunda apagaria a primeira. "
                  "Confira horas, distâncias, mirantes e climas repetidos ou que arredondam para o mesmo nome.")
    return "\n".join(linhas).rstrip() + "\n"


def contar(linhas):
    fotos = sum(1 for l in linhas if l.startswith(("foto ", "jogo ")))
    medidas = sum(1 for l in linhas if l.startswith("medir "))
    return quantos(fotos, "foto") + (f", {quantos(medidas, 'medida')} de custo" if medidas else "")


def dentro(caminho, pasta):
    caminho, pasta = os.path.normcase(os.path.abspath(caminho)), os.path.normcase(os.path.abspath(pasta))
    return caminho == pasta or caminho.startswith(pasta + os.sep)


def destino(saida, comando):
    """Onde o roteiro de uma volta é gravado e como citá-lo na bateria (relativo à raiz, se estiver nela)."""
    if "<" in saida or ">" in saida:
        falha(f"--saida {saida}: troque o que está entre < e > pelo nome de verdade, "
              f"por exemplo Builds/vis/cabelo/{comando}.txt")
    caminho = os.path.normpath(da_raiz(saida))
    if not caminho.lower().endswith(".txt"):
        falha(f"--saida {saida}: o roteiro é um arquivo .txt, por exemplo Builds/vis/<assunto>/{comando}.txt")
    if dentro(caminho, SKILL):
        falha(f"--saida {saida}: roteiro de uma volta não vai na pasta da skill. Use "
              f"--saida Builds/vis/<assunto>/{comando}.txt; os cinco prontos se refazem com \"roteiro.py prontos\"")
    if not dentro(caminho, RAIZ):
        return caminho, caminho
    if not dentro(caminho, os.path.join(RAIZ, "Builds")):
        print(f"aviso: {caminho} fica no repositório, fora de Builds/, e pode ir para o git; "
              "o lugar do roteiro de uma volta é Builds/vis/<assunto>/", file=sys.stderr)
    return caminho, os.path.relpath(caminho, RAIZ).replace(os.sep, "/")


def gravar(caminho, texto):
    try:
        os.makedirs(os.path.dirname(os.path.abspath(caminho)) or ".", exist_ok=True)
        with open(caminho, "w", encoding="utf-8", newline="\n") as arquivo:
            arquivo.write(texto)
    except OSError as erro:
        falha(f"não consegui gravar {caminho}: {erro}")


def cmd_prontos(args, ap):
    """Refaz (ou só confere) os cinco roteiros prontos, sempre com os parâmetros padrão."""
    pasta = da_raiz(args.saida) if args.saida else PASTA_DOS_PRONTOS
    diferentes = 0
    for arquivo, comando in PRONTOS:
        padrao = ap.parse_args([comando])
        padrao.pronto = True
        linhas = padrao.func(padrao)
        texto = montar(linhas)
        caminho = os.path.normpath(os.path.join(pasta, arquivo))
        if args.conferir:
            try:
                with open(caminho, encoding="utf-8", newline="") as existente:
                    estado = "igual" if existente.read() == texto else "DIFERENTE do que o programa gera hoje"
            except OSError:
                estado = "FALTA"
            diferentes += estado != "igual"
            print(f"{caminho}: {estado}")
        else:
            gravar(caminho, texto)
            print(f"{caminho}: {contar(linhas)}")
    if args.conferir and diferentes:
        print(f"{diferentes} de {len(PRONTOS)} fora do padrão: refaça com \"roteiro.py prontos\"")
        return 1
    return 0


def main(argv=None):
    console_utf8()
    argv = list(sys.argv[1:] if argv is None else argv)
    if argv and argv[0] == "cds" and "--" not in argv and not {"-h", "--help"} & set(argv):
        argv.insert(1, "--")  # "-10,15" é coordenada, não opção
    ap = argparse.ArgumentParser(prog="roteiro.py", description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="comando", required=True)

    s = sub.add_parser("sol", help="onde está o sol numa hora")
    s.add_argument("--hora", type=uma_hora, required=True)
    s.set_defaults(func=cmd_sol)

    s = sub.add_parser("cds", help="converte as coordenadas do dono para o roteiro: X Y [Z [H]], com vírgula ou espaço")
    s.add_argument("valores", nargs="+", help="10,15,108,35 ou 10 15 108 35; sem Z o ponto se apoia no chão")
    s.set_defaults(func=cmd_cds)

    geradores = []

    def gerador(nome, ajuda):
        p = sub.add_parser(nome, help=ajuda)
        p.add_argument("--saida", help="arquivo .txt do roteiro, em Builds/vis/<assunto>/ (padrão: a tela)")
        geradores.append(nome)
        return p

    def ponto(p, hora):
        p.add_argument("--u", type=numero, default=PONTO_PADRAO[0], help="metros para leste (padrão 503)")
        p.add_argument("--v", type=numero, default=PONTO_PADRAO[1], help="metros para norte (padrão 116)")
        if hora is not None:
            p.add_argument("--hora", type=uma_hora, default=hora, help=f"decimal com ponto (padrão {hora:g})")

    def com_medir(p, o_que):
        p.add_argument("--sem-medir", action="store_true", help=f"tira a ordem medir ({o_que})")
        p.add_argument("--medir", action="store_true", help=argparse.SUPPRESS)  # já é o padrão; aceito de comandos antigos

    s = gerador("matriz", "mirantes x horas x climas")
    s.add_argument("--mirantes", help="ids separados por vírgula (padrão: todos os 'shots' da região)")
    s.add_argument("--horas", default="6.2,10,17.8,18.3,23",
                   help="separadas por vírgula, em ordem crescente, decimal com ponto (padrão 6.2,10,17.8,18.3,23)")
    s.add_argument("--climas", default="Clear,Rain", help="Clear, Cloudy, Rain, Storm (padrão Clear,Rain)")
    com_medir(s, "o custo de cada mirante na primeira hora da lista")
    s.set_defaults(func=cmd_matriz)

    s = gerador("traco", "herói a várias distâncias")
    ponto(s, 10.0)
    s.add_argument("--rumo", type=numero, default=0.0, help="para onde o herói olha; a câmera fica na frente dele")
    s.add_argument("--distancias", default="3,8,15,25,40",
                   help="metros, separadas por vírgula, em ordem crescente (padrão 3,8,15,25,40)")
    s.add_argument("--fov", type=campo, default=60.0, help="campo de visão vertical (padrão 60, o do jogo)")
    com_medir(s, "o custo do quadro na última distância")
    s.set_defaults(func=cmd_traco)

    s = gerador("rosto", "a luz dando a volta no rosto")
    ponto(s, 8.0)
    s.add_argument("--voltas", type=int, default=8, help="quantas posições do rosto em relação ao sol")
    s.add_argument("--dist", type=positivo, default=1.5, help="distância da câmera ao rosto (padrão 1.5)")
    s.add_argument("--fov", type=campo, default=20.0, help="campo de visão vertical (padrão 20)")
    s.add_argument("--altura", type=positivo, default=1.5,
                   help="altura do meio do rosto acima do chão (1,52 no Kaya, 1,46 na Anahí)")
    s.set_defaults(func=cmd_rosto)

    s = gerador("contraluz", "sol atrás do herói: de perto, de corpo inteiro e contra o céu")
    ponto(s, 17.0)
    s.add_argument("--perto", type=positivo, default=1.9, help="distância dos planos perto e ceu (padrão 1.9)")
    s.add_argument("--longe", type=positivo, default=5.35,
                   help="distância do plano de corpo inteiro; o plano leva o nome dela em metros (padrão 5.35: plano 5m)")
    s.add_argument("--altura", type=positivo, default=1.55, help="altura do meio da cabeça acima do chão (padrão 1.55)")
    s.set_defaults(func=cmd_contraluz)

    s = gerador("cor", "herói e mundo em várias horas e climas")
    ponto(s, None)
    s.add_argument("--rumo", type=numero, default=0.0, help="para onde o herói olha (padrão 0, norte)")
    s.add_argument("--horas", default="6.2,10,17.8,23",
                   help="separadas por vírgula, em ordem crescente, decimal com ponto (padrão 6.2,10,17.8,23)")
    s.add_argument("--climas", default="Clear,Rain", help="Clear, Cloudy, Rain, Storm (padrão Clear,Rain)")
    s.add_argument("--dist", type=positivo, default=5.35, help="distância da vista fixa (padrão 5.35)")
    s.add_argument("--fov", type=campo, default=60.0, help="campo de visão vertical (padrão 60, o do jogo)")
    s.set_defaults(func=cmd_cor)

    s = sub.add_parser("prontos", help="refaz os cinco roteiros prontos da skill com os parâmetros padrão")
    s.add_argument("--saida", help="outra pasta para os cinco arquivos (padrão: <skill>/roteiros)")
    s.add_argument("--conferir", action="store_true",
                   help="não grava: diz se os arquivos estão iguais ao que o programa gera hoje (saída 1 se não)")
    s.set_defaults(func=None)

    args = ap.parse_args(argv)
    if args.comando == "prontos":
        return cmd_prontos(args, ap)
    sem_saida = [a for i, a in enumerate(argv) if not a.startswith("--saida") and (i == 0 or argv[i - 1] != "--saida")]
    args.origem = "roteiro.py " + " ".join(a for a in sem_saida if a != "--")
    linhas = args.func(args)
    if not linhas:
        return 0
    texto = montar(linhas)
    if not getattr(args, "saida", None):
        sys.stdout.write(texto)
        return 0
    caminho, citado = destino(args.saida, args.comando)
    gravar(caminho, texto)
    print(f"{caminho}: {contar(linhas)}")
    nome = re.sub(r"[^A-Za-z0-9_-]", "-", os.path.splitext(os.path.basename(caminho))[0])
    if " " in citado:
        print(f"na bateria: \"{nome}:-zxponto \\\"{citado}\\\"\"  (caminho com espaço pede aspas em volta dele, "
              "dentro da captura)")
    else:
        print(f"na bateria: \"{nome}:-zxponto {citado}\"")
    return 0


if __name__ == "__main__":
    sys.exit(main())

"""Monta Docs/Biblioteca-visual.html: tudo o que o jogo já tem para reaproveitar, com foto, chamada e lugar.

    python Tools/Biblioteca/biblioteca.py                      refaz a página
    python Tools/Biblioteca/biblioteca.py --confere            só confere (sai com 1 se houver peça sem registro, ou registro sem peça)
    python Tools/Biblioteca/biblioteca.py --foto <id> <foto.png> [esq,cima,dir,baixo]    guarda a foto de uma peça (corte em frações)

A lista está em lista.py, as fotos em fotos/ e o lugar da câmera de cada uma em fotos.py. Não edite o HTML à mão.
"""
import base64, datetime, glob, html, os, re, sys
from lista import CORES, FORA, SECOES, SHADERS

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.normpath(os.path.join(AQUI, "..", ".."))
JOGO = os.path.join(RAIZ, "Zeldexile", "Assets", "Zeldexile")
FOTOS = os.path.join(AQUI, "fotos")
LADO = (400, 300)


def le(caminho):
    return open(caminho, encoding="utf-8-sig", errors="replace").read()


CODIGO = {os.path.basename(f): le(f) for f in glob.glob(os.path.join(JOGO, "Scripts", "**", "*.cs"), recursive=True)}
CLASSES = {}
for _nome, _texto in CODIGO.items():
    for _c in re.findall(r"\b(?:class|struct|enum) (\w+)", _texto):
        CLASSES.setdefault(_c, []).append(_nome)
MODELOS = {re.sub(r"\.\w+$", "", os.path.basename(f)) for f in glob.glob(os.path.join(JOGO, "Resources", "**", "*.*"), recursive=True)}


def assinatura(classe, peca, onde=""):
    """Os parâmetros de uma peça, lidos do código; None se ela não existe mais. Peça aberta (internal) vem antes de privada de mesmo nome."""
    nomes = CLASSES.get(classe, [])
    aqui = [n for n in nomes if n in [os.path.basename(f) for f in chamadas(onde)]]
    for grupo in (aqui, nomes):
        for porta in ("internal|public", "private"):
            for nome in grupo:
                achados = re.findall(rf"^ +(?:{porta})(?: static)?(?: readonly)? [\w<>\[\],. ()?]+? {peca}(\(.*\)|\b)", CODIGO[nome], re.M)
                if achados:
                    return max(map(primeira, achados), key=len)
    return None


def primeira(a):
    nivel = 0
    for i, c in enumerate(a):
        nivel += (c == "(") - (c == ")")
        if nivel == 0:
            return a[:i + 1] if a.startswith("(") else ""
    return ""


def chamadas(texto):
    return [c.strip() for c in texto.split(",")]


def problemas():
    ruim, vistas = [], set()
    for secao, _, linhas in SECOES:
        for nome, foto, chamada, onde, _ in linhas:
            for c in chamadas(chamada):
                vistas.add(c)
                if "." in c:
                    if assinatura(*c.split(".")) is None:
                        ruim.append(f"{nome}: {c} não existe mais no código")
                elif c.startswith("ZX_"):
                    if c not in le(os.path.join(JOGO, "Resources", "Shaders", "Matter.cginc")):
                        ruim.append(f"{nome}: {c} não existe em Matter.cginc")
                elif c not in CLASSES and c not in MODELOS and not any(m.startswith(c + "_") for m in MODELOS) \
                        and f'"{c}"' not in CODIGO["Scatter.cs"] + CODIGO["TreeSpecies.cs"]:
                    ruim.append(f"{nome}: {c} não é classe, modelo nem espécie")
            for f in chamadas(onde):
                if f.endswith(".cs") and os.path.basename(f) not in CODIGO:
                    ruim.append(f"{nome}: o arquivo {f} não existe mais")
            if foto and not os.path.exists(os.path.join(FOTOS, foto + ".webp")):
                ruim.append(f"{nome}: falta a foto {foto}")
    # O que existe no jogo e ninguém registrou
    for nome, texto in CODIGO.items():
        if nome.startswith("CampCraft"):
            for p in re.findall(r"^        internal (?:static )?(?:void|Mesh) ([A-Z]\w+)\(", texto, re.M):
                if p not in FORA and "CampCraft." + p not in vistas:
                    ruim.append(f"sem registro: CampCraft.{p} ({nome})")
    for f in glob.glob(os.path.join(JOGO, "Resources", "World", "Esculturas", "*.bytes")):
        if os.path.basename(f)[:-6] not in vistas:
            ruim.append(f"sem registro: escultura {os.path.basename(f)}")
    especies = set(re.findall(r'const string \w+ = "(\w+)"', CODIGO["Scatter.cs"].split("IsTree")[0]))
    ruim += [f"sem registro: árvore {e}" for e in sorted(especies - vistas)]
    descritos = {n if n.endswith(".cginc") else n + (".cginc" if g.startswith("Trechos") else ".shader") for g, d in SHADERS.items() for n in d}
    pasta = os.path.join(JOGO, "Resources", "Shaders")
    existem = {f for f in os.listdir(pasta) if f.endswith((".shader", ".cginc"))}
    ruim += [f"sem registro: shader {f}" for f in sorted(existem - descritos)] + [f"shader {f} não existe mais" for f in sorted(descritos - existem)]
    return ruim


def guarda(nome, origem, corte=None):
    from PIL import Image
    im = Image.open(origem).convert("RGB")
    w, h = im.size
    if corte:
        a, b, c, d = corte
        im = im.crop((int(a * w), int(b * h), int(c * w), int(d * h)))
    else:
        lado = min(w, h * 4 // 3)
        im = im.crop(((w - lado) // 2, 0, (w + lado) // 2, h))
    im.thumbnail((LADO[0] * (2 if corte and im.width > im.height * 2 else 1), LADO[1] * 2), Image.LANCZOS)
    os.makedirs(FOTOS, exist_ok=True)
    im.save(os.path.join(FOTOS, nome + ".webp"), "WEBP", quality=80, method=6)


def tamanho(arquivo):
    from PIL import Image
    with Image.open(arquivo) as im:
        return im.width / im.height


def cartao(linha, secao):
    e = html.escape
    nome, foto, chamada, onde, uso = linha
    jeito = " vazia"
    if foto:
        arquivo = os.path.join(FOTOS, foto + ".webp")
        forma = tamanho(arquivo)
        jeito = " inteira" if not 1.25 < forma < 1.42 else ""
        dado = base64.b64encode(open(arquivo, "rb").read()).decode()
        quadro = f'<img alt="{e(nome)}" src="data:image/webp;base64,{dado}">'
    else:
        quadro = '<span>sem foto</span>'
    larga = "larga" if foto and forma > 1.8 else ""
    itens = []
    for c in chamadas(chamada):
        a = assinatura(*c.split("."), onde) if "." in c else ""
        dica = f' title="{e(c + a)}"' if a and a != "()" else ""
        itens.append(f'<button type="button" data-copia="{e(c)}"{dica}>{e(c.split(".")[-1]) if len(chamadas(chamada)) > 1 else e(c)}</button>'
                     + (f'<code class="par">{e(a)}</code>' if len(chamadas(chamada)) == 1 and a and a != "()" else ""))
    return (f'<article class="{larga}" data-busca="{e(" ".join([nome, secao, chamada, onde, uso]))}"><div class="foto{jeito}">{quadro}</div>'
            f'<h3>{e(nome)}</h3><p>{e(uso)}</p><div class="chama">{"".join(itens)}</div><p class="onde">{e(onde)}</p></article>')


def cores():
    """As paletas, lidas do código."""
    grupos = [("Código de cores do jogo", "Palette.cs", r"static readonly Color (\w+) = new Color\(([^)]*)\)", "Palette."),
              ("Peças de CampCraft", "CampCraft.cs", r"static readonly Color (\w+) = new Color\(([^)]*)\)", ""),
              ("Natureza (sufixo @ do modelo)", "NaturePalette.cs", r'\{ "(\w+)", new Color\(([^)]*)\)', "")]
    sai = ""
    for titulo, arquivo, busca, antes in grupos:
        amostras = ""
        for nome, valor in re.findall(busca, CODIGO[arquivo]):
            c = [min(1.0, float(v.strip().rstrip("f"))) for v in valor.split(",")[:3]]
            cor = "#" + "".join(f"{round(v * 255):02x}" for v in c)
            amostras += f'<button type="button" class="cor" data-copia="{antes}{nome}" data-pt="{CORES.get(nome.lower(), "")}" title="{CORES.get(nome.lower(), "")}"><i style="background:{cor}"></i>{nome}<small>{cor}</small></button>'
        sai += f'<h3 class="sub">{titulo} <small>{arquivo}</small></h3><div class="cores">{amostras}</div>'
    return sai


def monta():
    e = html.escape
    corpo = indice = ""
    total = 0
    for i, (secao, sobre, linhas) in enumerate(SECOES):
        indice += f'<a href="#s{i}">{e(secao)}</a>'
        corpo += f'<section id="s{i}"><h2>{e(secao)} <small>{len(linhas)}</small></h2><p class="sobre">{e(sobre)}</p><div class="grade">' + "".join(cartao(l, secao) for l in linhas) + "</div></section>"
        total += len(linhas)
    indice += '<a href="#cores">Cores</a><a href="#shaders">Shaders</a>'
    corpo += ('<section id="cores" class="fixa"><h2>Cores</h2><p class="sobre">Antes de escrever uma cor à mão, use uma destas. Clique para copiar o nome.</p>' + cores() + "</section>")
    corpo += '<section id="shaders"><h2>Shaders</h2><p class="sobre">Ficam em Resources/Shaders. Superfície nova veste um destes; shader novo só quando nenhum serve.</p>'
    for grupo, lista in SHADERS.items():
        corpo += f'<div class="tabela"><h3 class="sub">{e(grupo)}</h3><ul>' + "".join(
            f'<li data-busca="{e(n + " " + d + " shader")}"><b>{e(n.replace(".cginc", ""))}</b> {e(d)}</li>' for n, d in lista.items()) + "</ul></div>"
    corpo += "</section>"
    molde = le(os.path.join(AQUI, "molde.html"))
    for chave, valor in {"TOTAL": total, "DATA": datetime.date.today().strftime("%d/%m/%Y"), "INDICE": indice, "CORPO": corpo}.items():
        molde = molde.replace(f"@@{chave}@@", str(valor))
    destino = os.path.join(RAIZ, "Docs", "Biblioteca-visual.html")
    open(destino, "w", encoding="utf-8", newline="\n").write(molde)
    print(f"{destino}: {total} peças, {os.path.getsize(destino) / 1e6:.1f} MB")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    if "--foto" in sys.argv:
        i = sys.argv.index("--foto")
        guarda(sys.argv[i + 1], sys.argv[i + 2], [float(x) for x in sys.argv[i + 3].split(",")] if len(sys.argv) > i + 3 else None)
        sys.exit(0)
    ruim = problemas()
    print("\n".join(ruim) or "biblioteca em dia")
    if "--confere" in sys.argv:
        sys.exit(1 if ruim else 0)
    if any("falta a foto" in r for r in ruim):
        sys.exit(1)
    monta()

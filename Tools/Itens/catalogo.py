"""Monta Docs/Itens-do-jogo.html a partir da captura -zxitens: foto, nome no jogo e nome de drop de cada item.

    python Tools/Itens/catalogo.py <pasta da captura>/itens-lista.json Docs/Itens-do-jogo.html

O arquivo é um só: as fotos vão dentro dele. O PDF sai deste HTML (refaz.sh). Não edite os dois à mão.
"""
import base64, datetime, html, io, json, os, sys
from PIL import Image

LADO = 200  # px de cada foto; na página ela aparece com metade disso


def foto(caminho):
    im = Image.open(caminho).convert("RGBA")
    caixa = im.getchannel("A").getbbox()
    if caixa:
        im = im.crop(caixa)
    im.thumbnail((LADO, LADO), Image.LANCZOS)
    sai = io.BytesIO()
    im.save(sai, "WEBP", quality=86, method=6)
    return "data:image/webp;base64," + base64.b64encode(sai.getvalue()).decode()


def cartao(item, pasta):
    e = html.escape
    fotos = item["fotos"]
    dados = [open(os.path.join(pasta, f["arquivo"]), "rb").read() for f in fotos]
    iguais = len(dados) == 2 and dados[0] == dados[1]
    if iguais:
        fotos = fotos[:1]
    quadros = "".join(
        f'<figure><img alt="{e(item["nome"])}" src="{foto(os.path.join(pasta, f["arquivo"]))}">'
        + (f'<figcaption>{e(f["heroi"])}</figcaption>' if len(fotos) > 1 else "") + "</figure>" for f in fotos)
    if item["outro"]:
        nome = f'{e(item["nome_kaya"])} <small>(Kaya)</small><br>{e(item["nome_anahi"])} <small>(Anahí)</small>'
    else:
        nome = e(item["nome"])
    drops = [item["drop"]] + ([item["outro"]] if item["outro"] else [])
    botoes = '<span class="ou">ou</span>'.join(f'<button type="button" title="Copiar o comando">{e(d).replace("_", "_<wbr>")}</button>' for d in drops)
    so = f'<p class="so">Exclusivo: {e(item["exclusivo"])}</p>' if item["exclusivo"] else ""
    busca = " ".join([item["secao"], item["nome_kaya"], item["nome_anahi"], *drops, item["exclusivo"]])
    return (f'<article class="{"dois" if len(fotos) > 1 else ""}" data-busca="{e(busca)}" data-so="{e(item["exclusivo"])}">'
            f'<div class="fotos">{quadros}</div><h3>{nome}</h3>{so}<div class="drop">{botoes}</div></article>')


def main(lista, destino):
    pasta = os.path.dirname(os.path.abspath(lista))
    dados = json.load(open(lista, encoding="utf-8"))
    itens = dados["itens"]
    secoes = []
    for item in itens:
        if not secoes or secoes[-1][0] != item["secao"]:
            secoes.append((item["secao"], []))
        secoes[-1][1].append(item)
    assert len({s for s, _ in secoes}) == len(secoes), "seção repetida"
    corpo = "".join(f'<section id="s{i}"><h2>{html.escape(s)} <small>{len(l)}</small></h2><div class="grade">'
                    + "".join(cartao(x, pasta) for x in l) + "</div></section>" for i, (s, l) in enumerate(secoes))
    indice = "".join(f'<a href="#s{i}">{html.escape(s)}</a>' for i, (s, _) in enumerate(secoes))
    molde = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "molde.html"), encoding="utf-8").read()
    # O build lê esta assinatura para saber se a lista de itens mudou (Editor/ItemCatalogue.cs).
    pagina = (molde.replace("@@ASSINATURA@@", dados["assinatura"]).replace("@@INDICE@@", indice).replace("@@CORPO@@", corpo).replace("@@TOTAL@@", str(len(itens)))
              .replace("@@DATA@@", datetime.date.today().strftime("%d/%m/%Y")))
    open(destino, "w", encoding="utf-8", newline="\n").write(pagina)
    print(f"{len(itens)} itens em {len(secoes)} seções: {destino} ({len(pagina) // 1024} KB)")


main(*sys.argv[1:3])

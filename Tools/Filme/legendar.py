"""Compõe falas e letreiros de Quando eu acordar. Python 3.10+, biblioteca padrão.

Execute python Tools/Filme/legendar.py anahi ou substitua anahi por kaya.
Aplique no FFmpeg após a montagem em 1920x1080 com o relógio iniciado em zero,
por exemplo -vf ass=Builds/Filme/anahi/legendas.ass na raiz do projeto.
"""
import argparse
import csv
from decimal import Decimal
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Art/Filme'
SCRIPT = ART / 'roteiro'
NAMES = {'anahi': 'Anahí', 'kaya': 'Kaya'}
CHILDREN = {2, 3, 5, 38, 39, 41, 48, 58, 60}

# As cores do ASS são escritas como transparência, azul, verde, vermelho.
HEADER = """[Script Info]
Title: Exzel — Quando eu acordar · {hero}
ScriptType: v4.00+
PlayResX: 1920
PlayResY: 1080
WrapStyle: 2
ScaledBorderAndShadow: yes
YCbCr Matrix: TV.709

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Fala,Segoe UI Semibold,61,&H00F5FAFF,&H00FFFFFF,&H190D0A11,&H6608050D,0,0,0,0,100,100,0,0,1,3.1,1.7,2,96,96,76,1
Style: Nome,Segoe UI Semibold,37,&H009DD3FF,&H00FFFFFF,&H180C0711,&H5608050B,0,0,0,0,100,100,3.5,0,1,2.5,1.4,2,96,96,140,1
Style: Registro,Georgia,77,&H00DFF5FF,&H00FFFFFF,&H3F100B14,&H440A050F,0,-1,0,0,100,100,1,0,1,1.7,2.2,5,0,0,0,1
Style: Local,Georgia,72,&H00DEFAFF,&H00FFFFFF,&H4A110915,&H350A050F,0,0,0,0,100,100,2.3,0,1,1.65,2,4,0,0,0,1
Style: Cabecalho,Segoe UI Semibold,42,&H0096D2FF,&H00FFFFFF,&H31100915,&H420A050F,0,0,0,0,100,100,5,0,1,1.6,2,4,0,0,0,1
Style: Tempo,Georgia,69,&H00DEFAFF,&H00FFFFFF,&H42100915,&H350A050F,0,0,0,0,100,100,3,0,1,1.8,2.2,5,0,0,0,1
Style: Exzel,Georgia,218,&H00D4F2FF,&H00FFFFFF,&H14284479,&H64090711,-1,0,0,0,100,100,16,0,1,3.8,3,5,0,0,0,1
Style: Ouro,Georgia,60,&H0092D3FF,&H00FFFFFF,&H56263C65,&H6F070814,0,0,0,0,100,100,0,0,1,1.3,1.5,5,0,0,0,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""


def centis(seconds):
    return int(Decimal(str(seconds)) * 100)


def srt_time(stamp):
    h, m, s = stamp.replace(',', '.').split(':')
    return 360000 * int(h) + 6000 * int(m) + centis(s)


def ass_time(cs):
    minutes, cs = divmod(cs, 6000)
    return f'{minutes//60}:{minutes%60:02}:{cs//100:02}.{cs%100:02}'


def event(start, end, style, text, layer=2, actor=''):
    return start, f'Dialogue: {layer},{ass_time(start)},{ass_time(end)},{style},{actor},0,0,0,,{text}'


def captions(hero, retakes):
    # As subdivisões do SRT têm índices próprios. A janela de tempo indica
    # a fala original, inclusive quando duas ou três legendas dividem uma fala.
    with (SCRIPT / 'falas.csv').open(encoding='utf-8-sig', newline='') as file:
        lines = list(csv.DictReader(file))
    srt = (SCRIPT / (hero.title() + '.srt')).read_text(encoding='utf-8-sig')
    matched = {int(line['id']): [] for line in lines}
    previous = 0
    for cue in re.split(r'\n\s*\n', srt.strip()):
        index, stamps, *words = cue.splitlines()
        start, end = map(srt_time, stamps.split(' --> '))
        line = next((item for item in lines if centis(item['inicio']) <= start
                     and end <= centis(item['fim'])), None)
        if not line or not previous <= start < end or not words or len(words) > 2:
            raise ValueError(f'Conferir bloco {index} do SRT')
        previous = end
        number = int(line['id'])
        matched[number].extend(words)
        name = {'Crianca': NAMES[hero], 'Jovem': NAMES[hero], 'Guardia': 'Guardiã',
                'Bastiao': 'Bastião'}.get(line['pessoa'], line['pessoa'])
        if number in CHILDREN and number not in retakes:
            # Duas legendas no mesmo fôlego de Lira. Uma única linha por vez
            # mantém o nome na mesma altura durante a pergunta inteira.
            if number == 3:
                words = [' '.join(words)]
            yield event(start, end, 'Nome', r'{\pos(960,940)\blur0.55}' + name.upper(), 4, name)
        yield event(start, end, 'Fala', r'{\blur0.45}' + r'\N'.join(words), 3, name)
    for line in lines:
        number = int(line['id'])
        if ' '.join(matched[number]).split() != line[hero].split():
            raise ValueError(f'Texto da fala {number} difere entre o SRT e o CSV')


def cards():
    # O halo escurece a imagem apenas atrás da tipografia. O desenho de oito
    # pontas segue a estrela do astrolábio e da presilha de Lira.
    def title(a, b, x, y, style, text, fade=(500, 450), fx='', layer=2):
        tags = rf'\pos({x},{y})\fad({fade[0]},{fade[1]})'
        if layer == 2:
            shade = r'\bord9\shad0\blur16\1c&H0E0815&\3c&H0E0815&\alpha&H41&'
            yield event(centis(a), centis(b), style, '{'+tags+fx+shade+'}'+text, 0)
        yield event(centis(a), centis(b), style, '{'+tags+fx+'}'+text, layer)

    for a, b, top, bottom in (
            (.65, 5.35, 'TEKOA', 'Há dezesseis anos'),
            (562.75, 568.25, 'VALE DOS POMARES', 'Pouso da Lua Mansa')):
        yield from title(a, b, 147, 823, 'Cabecalho', top, (610, 690))
        yield from title(a+.18, b, 144, 892, 'Local', bottom, (590, 690))

    yield from title(52, 56, 960, 680, 'Cabecalho', 'Febre cinzenta',
                     (280, 360), r'\an5\fs49\fsp3')
    yield from title(52.47, 56, 960, 759, 'Registro', 'Lira, 9 anos', (360, 360))
    yield from title(72.4, 76.8, 960, 839, 'Tempo', 'Dois anos depois')
    yield from title(387.4, 392.6, 960, 839, 'Tempo', 'Catorze anos depois da Rapyta')

    star = ('m 0 -39 l 5 -8 19 -19 9 -5 39 0 9 5 19 19 5 8 0 39 '
            '-5 8 -19 19 -9 5 -39 0 -9 -5 -19 -19 -5 -8 '
            'm -310 0 l -55 -2 -45 0 -55 2 m 310 0 l 55 2 45 0 55 -2')
    # As coordenadas do caminho vetorial são relativas ao centro do enfeite.
    yield from title(505, 510, 960, 315, 'Ouro', star, (730, 700), r'\an7\p1')
    yield from title(505, 510, 968, 457, 'Exzel', 'EXZEL', (780, 700),
                     r'\fscx96\fscy96\t(0,5000,\fscx103\fscy103)')


def main(hero):
    folders = [base / 'retakes' / hero for base in (ART / 'vozes', ART, ROOT)]
    retakes = {i for i in CHILDREN if any((p / f'{i:03}.wav').is_file() for p in folders)}
    if hero == 'kaya':
        retakes |= {i for i in CHILDREN - {39,41}
                    if any((p.parent / 'anahi' / f'{i:03}.wav').is_file() for p in folders)}
    events = [*captions(hero, retakes), *cards()]
    events.sort(key=lambda e: e[0])
    out = ROOT / 'Builds/Filme' / hero / 'legendas.ass'
    out.parent.mkdir(parents=True, exist_ok=True)
    body = '\n'.join(row for _, row in events)
    out.write_text(HEADER.format(hero=NAMES[hero]) + body + '\n', encoding='utf-8-sig')
    print(out, '- Nomes em cena nas falas', sorted(CHILDREN - retakes))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('heroi', choices=NAMES)
    main(parser.parse_args().heroi)

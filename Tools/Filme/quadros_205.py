"""Extract still references from the two clean cuts and three existing animations."""

import csv
import json
import shutil
import struct
import subprocess
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import imageio_ffmpeg


ROOT = Path(__file__).resolve().parents[2]
FILM = ROOT / 'Art/Filme'
SCRIPT = FILM / 'roteiro'
OUT = FILM / 'Curta-3m25/referencias'
FPS = 24
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()


def tc(frame):
    return f'{frame // (60 * FPS):02}:{frame // FPS % 60:02}:{frame % FPS:02}'


def selected_shots():
    with (SCRIPT / 'Mapa-de-montagem.csv').open(encoding='utf-8-sig', newline='') as stream:
        shots = list(csv.DictReader(stream))
    cuts = []
    for line in (SCRIPT / 'cortes.txt').read_text(encoding='utf-8-sig').splitlines():
        if line.strip() and not line.startswith('#'):
            start, code, *fade = line.split()
            cuts.append((round(float(start) * FPS), code, int(fade[0]) if fade else 0))
    assert len(shots) + 1 == len(cuts) and cuts[-1] == (570 * FPS, 'fim', 0)
    variants = {v for row in json.loads((SCRIPT / 'kaya.json').read_text(encoding='utf8')) for v in row}
    assert len(variants) == 45
    best = {}
    for row, (start, code, fade), (end, _, _) in zip(shots, cuts, cuts[1:]):
        assert (row['Entrada mm:ss:quadro'], row['Saída mm:ss:quadro'], row['Código'],
                int(row['Fusão em quadros'])) == (tc(start), tc(end), code, fade)
        if not code.isdigit():
            continue
        assert (row['Anahí'] != row['Kaya']) == (int(code) in variants)
        # Exclude the initial fade, any incoming dissolve and the closing fade in filmar.py.
        first, last = max(19, start + fade), min(cuts[-1][0] - 29, end) - 1
        assert first <= last
        if code not in best or last - first > best[code][1] - best[code][0]:
            best[code] = first, last, row
    expected = {str(100 * i + j) for i in range(1, 16) for j in range(1, 10)} | {'610'}
    assert best.keys() == expected and variants <= set(map(int, best))
    batches = {}
    for hero, label in [('anahi', 'Anahí'), ('kaya', 'Kaya')]:
        batch = batches[ROOT / f'Builds/Filme/{hero}/limpo.mp4'] = {}
        for code, (first, last, row) in best.items():
            if hero == 'kaya' and int(code) not in variants:
                continue
            frame = (first + last) // 2
            batch[frame] = (f'{hero}/{int(code):04}.jpg', row['Plano'], row[label],
                            tc(first), tc(last), row['Fusão em quadros'],
                            'Centro do maior intervalo sem fusão, entrada ou saída em preto.')
    animations = [('astrolabio', 144, 'Aros do astrolábio inteiros, antes de a lua mudar de cor.'),
                  ('lua', 192, 'Lua totalmente vermelha com o reflexo no mar.'),
                  ('voo', 84, 'Vista da asa sobre a enseada, com a canoa à frente.')]
    for name, frame, reason in animations:
        batches[FILM / f'planos/{name}.mp4'] = {
            frame: (f'anahi/{name}.jpg', '', name + '.mp4', '', '', '', reason)}
    return batches


def extract(item):
    src, batch = item
    frames = sorted(batch)
    selector = "select='" + '+'.join(f'eq(n,{i})' for i in frames) + "'"
    rows = []
    with tempfile.TemporaryDirectory(prefix='exzel-frames-') as tmp:
        subprocess.run([FFMPEG, '-nostdin', '-v', 'error', '-xerror', '-threads', '6',
                        '-i', str(src), '-vf', selector, '-an', '-fps_mode', 'passthrough',
                        '-q:v', '1', '-c:v', 'mjpeg', '-threads', '3', '-enc_time_base', '1:24',
                        '-frame_pts', '1', str(Path(tmp) / '%08d.jpg')], check=True)
        assert [int(p.stem) for p in sorted(Path(tmp).glob('*.jpg'))] == frames, src
        for frame in frames:
            path, shot, cell, first, last, fade, reason = batch[frame]
            photo = Path(tmp) / f'{frame:08}.jpg'
            data = photo.read_bytes()
            offset = data.index(b'\xff\xc0')
            height, width = struct.unpack_from('>HH', data, offset + 5)
            assert (width, height) == (1920, 1080) and data.endswith(b'\xff\xd9')
            (OUT / path).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(photo, OUT / path)
            rows.append([path, src.relative_to(ROOT).as_posix(), tc(frame), frame, shot, cell,
                         first, last, fade, reason, width, height])
    print(f'{src.name} ({src.parent.name}) — {len(rows)}', flush=True)
    return rows


def main():
    with ThreadPoolExecutor(max_workers=2) as pool:
        rows = [row for batch in pool.map(extract, selected_shots().items()) for row in batch]
    assert len(rows) == len({row[0] for row in rows}) == 184
    assert all((OUT / row[0]).is_file() for row in rows)
    with (OUT / 'indice.csv').open('w', encoding='utf-8-sig', newline='') as stream:
        writer = csv.writer(stream)
        writer.writerow(['Referência', 'Fonte', 'TC da fonte mm:ss:quadro (24 fps)',
                         'Quadro da fonte (base 0)', 'Plano do mapa', 'Origem da ilustração',
                         'Início limpo', 'Último quadro limpo', 'Fusão de entrada (quadros)',
                         'Critério', 'Largura', 'Altura'])
        writer.writerows(sorted(rows))
    print('184 quadros em 1920 × 1080. Nenhuma referência ausente.')


if __name__ == '__main__':
    main()

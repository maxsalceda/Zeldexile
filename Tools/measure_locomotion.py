"""Compara uma ou mais sequências CSV de -zxstride. Só usa a biblioteca padrão."""

import argparse
import csv
from math import hypot
from pathlib import Path
from statistics import mean


# Intervalos semiabertos do piloto de BuildCapture.StrideSequence a 30 fps.
# Separar as manobras evita misturar uma freada com o custo de um passo regular.
WINDOWS = [
    ("Caminhada", 22, 62), ("Corrida", 94, 126), ("Sprint", 160, 188),
    ("Caminhada antes da volta", 231, 258), ("Caminhada de volta", 286, 317),
    ("Corrida de volta", 353, 386), ("Freada da caminhada", 62, 84),
    ("Freada da corrida", 126, 147), ("Freada do sprint", 188, 210),
    ("Inversão na caminhada", 258, 286), ("Inversão na corrida", 386, 410),
    ("Inversão no sprint", 438, 464),
]


def sample(rows, start, end):
    """Mede o mesmo ponto material entre quadros, inclusive na troca de sensor."""
    paths = []
    worst = 0.0
    frame = start
    minimum = float("inf")
    for base in (0, 4):
        # Os sensores 3 e 7 são joelheiras.
        previous = None
        path = None
        for row in rows[start:end]:
            j = min(range(base, base + 3), key=lambda i: row[f"gap{i}"])
            gap = row[f"gap{j}"]
            minimum = min(minimum, gap)
            if gap >= 0.012:
                if path is not None:
                    paths.append(path)
                path = None
            elif path is None:
                path = 0.0
            else:
                drift = hypot(row[f"x{j}"] - previous[f"x{j}"], row[f"z{j}"] - previous[f"z{j}"])
                path += drift
                if drift > worst:
                    worst, frame = drift, int(row["i"])
            previous = row
        if path is not None:
            paths.append(path)
    return paths, minimum, worst, frame


def report(filename):
    with filename.open(encoding="utf-8-sig", newline="") as source:
        rows = [{k: float(v) for k, v in row.items()} for row in csv.DictReader(source)]
    if len(rows) != 516 or any(row["i"] != i for i, row in enumerate(rows)):
        raise ValueError(f"{filename} precisa conter todos os quadros de 0 a 515")
    print(f"\n{filename}  (mm, apoio abaixo de 12 mm, inclui apoios parciais nas bordas)")
    print("Janela                      n    média   máximo    solo   pico/quadro   quadro")
    for name, start, end in WINDOWS:
        paths, low, peak, frame = sample(rows, start, end)
        if not paths:
            print(f"{name:26}  sem contato")
            continue
        print(f"{name:26} {len(paths):2d} {mean(paths)*1000:8.1f} {max(paths)*1000:8.1f}"
              f" {low*1000:7.1f} {peak*1000:13.1f} {frame:8d}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("files", nargs="+", type=Path)
    for path in parser.parse_args().files:
        report(path)

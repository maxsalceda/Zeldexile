"""
Turns a painted (lit) texture into flat anime colors: the baked shadows and highlights go away, each material
keeps one tone. The colors are grouped by hue and saturation (k-means in Lab, lightness weighted low, so a shadowed
green and a lit green fall in the same group); every pixel then moves most of the way to its group's lit tone.
Very dark lines (eyes, seams) are kept. UVs are untouched, so the texture still fits the same mesh and rig.

python Tools/anime_texture.py input.png output.png [colors=14] [flatness=0.85] [size=2048]
"""
import sys

import numpy as np
from PIL import Image, ImageFilter


def srgb_to_lab(rgb):
    c = rgb / 255.0
    c = np.where(c > 0.04045, ((c + 0.055) / 1.055) ** 2.4, c / 12.92)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    xyz = c @ m.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def lab_to_srgb(lab):
    fy = (lab[..., 0] + 16) / 116
    fx = fy + lab[..., 1] / 500
    fz = fy - lab[..., 2] / 200
    f = np.stack([fx, fy, fz], -1)
    xyz = np.where(f ** 3 > 0.008856, f ** 3, (f - 16 / 116) / 7.787) * np.array([0.95047, 1.0, 1.08883])
    m = np.array([[3.2406, -1.5372, -0.4986], [-0.9689, 1.8758, 0.0415], [0.0557, -0.2040, 1.0570]])
    c = np.clip(xyz @ m.T, 0, 1)
    c = np.where(c > 0.0031308, 1.055 * c ** (1 / 2.4) - 0.055, 12.92 * c)
    return np.clip(c * 255, 0, 255)


def kmeans(x, k, iters=25, seed=1):
    rng = np.random.default_rng(seed)
    centers = x[rng.choice(len(x), k, replace=False)]
    for _ in range(iters):
        d = ((x[:, None, :] - centers[None]) ** 2).sum(-1)
        label = d.argmin(1)
        for j in range(k):
            pts = x[label == j]
            if len(pts):
                centers[j] = pts.mean(0)
    return centers


def main():
    src, dst = sys.argv[1], sys.argv[2]
    k = int(sys.argv[3]) if len(sys.argv) > 3 else 14
    flat = float(sys.argv[4]) if len(sys.argv) > 4 else 0.85
    size = int(sys.argv[5]) if len(sys.argv) > 5 else 2048
    img = Image.open(src).convert("RGB").resize((size, size), Image.LANCZOS)
    # A light blur first, so brush noise does not split groups.
    rgb = np.asarray(img.filter(ImageFilter.GaussianBlur(1.2)), dtype=np.float64)
    lab = srgb_to_lab(rgb)
    weight = np.array([0.35, 1.0, 1.0])  # lightness counts little: shadow and light of one color group together
    feats = (lab * weight).reshape(-1, 3)
    sample = feats[np.random.default_rng(0).choice(len(feats), 60000, replace=False)]
    centers = kmeans(sample, k)
    label = np.empty(len(feats), dtype=np.int32)
    for s in range(0, len(feats), 400000):
        d = ((feats[s:s + 400000, None, :] - centers[None]) ** 2).sum(-1)
        label[s:s + 400000] = d.argmin(1)
    flat_lab = lab.reshape(-1, 3).copy()
    for j in range(k):
        mask = label == j
        if not mask.any():
            continue
        group = flat_lab[mask]
        tone = np.array([np.percentile(group[:, 0], 65), np.median(group[:, 1]), np.median(group[:, 2])])
        flat_lab[mask] = group + (tone - group) * flat
    flat_lab = flat_lab.reshape(lab.shape)
    # Keep the darkest lines (pupils, seams, outlines painted in the texture).
    raw = srgb_to_lab(np.asarray(img, dtype=np.float64))
    lines = raw[..., 0] < 30
    flat_lab[lines] = raw[lines]
    out = Image.fromarray(lab_to_srgb(flat_lab).astype(np.uint8))
    out = out.filter(ImageFilter.ModeFilter(3))
    out.save(dst)
    print("ANIME", dst, "colors", k, "flatness", flat)


if __name__ == "__main__":
    main()

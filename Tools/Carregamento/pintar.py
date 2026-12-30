"""Prepara o logo do carregamento a partir do logotipo transparente: o nome e a espada na frente, o anel de runas solto atrás.

O jogo o desenha fora da Unity (UI/LoadingArt.cs), então a arte vai crua, em BGRA pré-multiplicado:
"EXCG", largura e altura da frente, lado do anel, centro do anel na frente (x, y), depois os pontos da frente e os do anel, tudo em gzip.
Uso: python Tools/Carregamento/pintar.py [pasta das provas]
"""
from pathlib import Path
import gzip, struct, sys
import numpy as np
from PIL import Image, ImageFilter

root = Path(__file__).resolve().parents[2]
logo = Image.open(next(root.glob('Logotipo EXZEL*.png'))).convert('RGBA')
a = np.array(logo).astype('f4')
H, W = a.shape[:2]
CX, CY = 890.0, 444.0            # meio do anel no logotipo
IN, OUT = 312.0, 470.0           # do lado de dentro da faixa até a ponta das estrelas
y, x = np.mgrid[0:H, 0:W].astype('f4')
r = np.hypot(x-CX, y-CY)

# A frente: na coroa do anel fica só o que é ouro, com o contorno escuro dele, e a lâmina da espada.
gold = (a[..., 0] > a[..., 2]+38) & (a[..., 3] > 60)
gold = Image.fromarray((gold*255).astype('u1')).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
keep = np.array(gold.filter(ImageFilter.MaxFilter(17)).filter(ImageFilter.GaussianBlur(1.5))).astype('f4')/255
half = np.where(y > CY, np.interp(y, [600, 655, 700, 885], [66, 66, 44, 3]), np.interp(y, [0, 90, 140, 260], [0, 0, 20, 60]))
keep = np.maximum(keep, np.clip(half-np.abs(x-CX), 0, 1))
keep = np.where((r > IN) & (r < OUT), keep, 1)
front = a.copy()
front[..., 3] *= keep

# O anel inteiro: dois trechos limpos do alto, um de cada lado da espada, quatro vezes em volta.
S = 2*int(OUT)
gy, gx = np.mgrid[0:S, 0:S].astype('f4')
gx += .5-S/2; gy += .5-S/2
rr = np.hypot(gx, gy)
turn = np.degrees(np.arctan2(gx, -gy)) % 90
def take(deg):
    t = np.radians(deg)
    px, py = CX+rr*np.sin(t), CY-rr*np.cos(t)
    x0, y0 = np.floor(px).astype(int), np.floor(py).astype(int)
    fx, fy = (px-x0)[..., None], (py-y0)[..., None]
    pre = a*np.concatenate([np.repeat(a[..., 3:]/255, 3, 2), np.ones((H, W, 1), 'f4')], 2)
    get = lambda yy, xx: pre[np.clip(yy, 0, H-1), np.clip(xx, 0, W-1)]*((yy >= 0) & (yy < H) & (xx >= 0) & (xx < W))[..., None]
    return (get(y0, x0)*(1-fx)+get(y0, x0+1)*fx)*(1-fy)+(get(y0+1, x0)*(1-fx)+get(y0+1, x0+1)*fx)*fy
# Direita: 11 a 60 graus. Esquerda: -50 a -11. As emendas se misturam em 2 graus.
one, two = take(turn+11), take(turn-49-50)
soft = lambda v: np.clip(v, 0, 1)[..., None]
k = soft((turn-48)/2)
ring = one*(1-k)+two*k
k = soft((turn-88)/2)
ring = ring*(1-k)+take(turn-90+11)*k
ring *= np.clip(np.minimum(rr-IN-4, OUT-rr), 0, 1)[..., None]

pre = front.copy()
pre[..., :3] *= front[..., 3:]/255
# As estrelas do anel passam um pouco do alto e do pé da arte quando ele gira.
M = 40
pre = np.pad(pre, ((M, M), (0, 0), (0, 0)))
def shrink(v, w, h):
    return np.stack([np.array(Image.fromarray(v[..., c]).resize((w, h), Image.Resampling.BOX)) for c in range(4)], 2)
K = 720/W
FW, FH, RS = 720, round((H+2*M)*K), round(S*K)
f8 = np.clip(np.rint(shrink(pre, FW, FH)), 0, 255).astype('u1')
r8 = np.clip(np.rint(shrink(ring, RS, RS)), 0, 255).astype('u1')
out = root/'Zeldexile/Assets/StreamingAssets/Carregamento.bin'
data = b'EXCG'+struct.pack('<iiiff', FW, FH, RS, CX*K, (CY+M)*K)+f8[..., [2, 1, 0, 3]].tobytes()+r8[..., [2, 1, 0, 3]].tobytes()
out.write_bytes(gzip.compress(data, 9, mtime=0))
print(out, out.stat().st_size, 'bytes; frente', FW, FH, 'anel', RS)

if len(sys.argv) > 1:
    where = Path(sys.argv[1]); where.mkdir(parents=True, exist_ok=True)
    def show(v, name):
        al = v[..., 3:].astype('f4')/255
        Image.fromarray((v[..., :3]+(1-al)*np.array([30, 40, 52])).clip(0, 255).astype('u1')).save(where/name)
    show(f8, 'frente.png'); show(r8, 'anel.png')
